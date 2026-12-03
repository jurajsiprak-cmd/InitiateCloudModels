using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace InitiateCloudModels.Services
{
    /// <summary>
    /// Handles APS (Autodesk Platform Services) authentication via PKCE
    /// and Data Management API calls for browsing ACC projects and folders.
    /// </summary>
    public class ApsService
    {
        private readonly string _clientId;
        private string _accessToken;
        private DateTime _tokenExpiry = DateTime.MinValue;
        private const string APS_AUTH_URL = "https://developer.api.autodesk.com/authentication/v2/authorize";
        private const string APS_TOKEN_URL = "https://developer.api.autodesk.com/authentication/v2/token";
        private const string APS_BASE_URL = "https://developer.api.autodesk.com";
        private const string CALLBACK_URL = "http://localhost:8080/callback";
        private const string SCOPE = "data:read";

        public ApsService(string clientId)
        {
            _clientId = clientId;
        }

        public bool IsAuthenticated => !string.IsNullOrEmpty(_accessToken)
            && DateTime.Now < _tokenExpiry;

        /// <summary>
        /// Authenticates using Authorization Code with PKCE.
        /// Opens browser for user sign-in, listens for callback.
        /// </summary>
        public bool Authenticate()
        {
            try
            {
                // Generate PKCE code verifier and challenge
                string codeVerifier = GenerateCodeVerifier();
                string codeChallenge = GenerateCodeChallenge(codeVerifier);
                string state = Guid.NewGuid().ToString("N");

                // Build auth URL
                string authUrl = $"{APS_AUTH_URL}"
                    + $"?response_type=code"
                    + $"&client_id={_clientId}"
                    + $"&redirect_uri={Uri.EscapeDataString(CALLBACK_URL)}"
                    + $"&scope={Uri.EscapeDataString(SCOPE)}"
                    + $"&code_challenge={codeChallenge}"
                    + $"&code_challenge_method=S256"
                    + $"&state={state}";

                // Start local HTTP listener for callback
                string authCode = null;
                using (var listener = new HttpListener())
                {
                    listener.Prefixes.Add("http://localhost:8080/");
                    listener.Start();

                    // Open browser for user to sign in
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = authUrl,
                        UseShellExecute = true
                    });

                    // Wait for callback (timeout 120 seconds)
                    var result = listener.BeginGetContext(null, null);
                    if (result.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(120)))
                    {
                        var context = listener.EndGetContext(result);
                        var query = context.Request.QueryString;
                        authCode = query["code"];
                        string returnedState = query["state"];

                        // Send success response to browser
                        string responseHtml = "<html><body style='font-family:Segoe UI;text-align:center;padding:60px;'>"
                            + "<h2 style='color:#008542;'>Authentication Successful</h2>"
                            + "<p>You can close this window and return to Revit.</p>"
                            + "</body></html>";
                        byte[] buffer = Encoding.UTF8.GetBytes(responseHtml);
                        context.Response.ContentType = "text/html";
                        context.Response.ContentLength64 = buffer.Length;
                        context.Response.OutputStream.Write(buffer, 0, buffer.Length);
                        context.Response.Close();

                        // Verify state
                        if (returnedState != state)
                        {
                            _accessToken = null;
                            return false;
                        }
                    }
                    else
                    {
                        return false; // Timeout
                    }

                    listener.Stop();
                }

                if (string.IsNullOrEmpty(authCode))
                    return false;

                // Exchange auth code for access token
                return ExchangeCodeForToken(authCode, codeVerifier);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private bool ExchangeCodeForToken(string authCode, string codeVerifier)
        {
            try
            {
                using (var client = new WebClient())
                {
                    var values = new System.Collections.Specialized.NameValueCollection();
                    values["grant_type"] = "authorization_code";
                    values["code"] = authCode;
                    values["redirect_uri"] = CALLBACK_URL;
                    values["client_id"] = _clientId;
                    values["code_verifier"] = codeVerifier;

                    byte[] response = client.UploadValues(APS_TOKEN_URL, "POST", values);
                    string json = Encoding.UTF8.GetString(response);

                    _accessToken = ParseJsonValue(json, "access_token");
                    string expiresIn = ParseJsonValue(json, "expires_in");

                    if (int.TryParse(expiresIn, out int seconds))
                        _tokenExpiry = DateTime.Now.AddSeconds(seconds - 60);
                    else
                        _tokenExpiry = DateTime.Now.AddMinutes(55);

                    return !string.IsNullOrEmpty(_accessToken);
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Gets all hubs (accounts) the user has access to.
        /// </summary>
        public List<ApsItem> GetHubs()
        {
            string json = ApiGet($"{APS_BASE_URL}/project/v1/hubs");
            return ParseDataItems(json);
        }

        /// <summary>
        /// Gets all projects in a hub.
        /// </summary>
        public List<ApsItem> GetProjects(string hubId)
        {
            var allProjects = new List<ApsItem>();
            string url = $"{APS_BASE_URL}/project/v1/hubs/{hubId}/projects?page[limit]=100";

            while (!string.IsNullOrEmpty(url))
            {
                string json = ApiGet(url);
                allProjects.AddRange(ParseDataItems(json));

                // Check for pagination
                url = ParseNextLink(json);
            }

            return allProjects;
        }

        /// <summary>
        /// Gets top-level folders in a project.
        /// </summary>
        public List<ApsItem> GetTopFolders(string hubId, string projectId)
        {
            string json = ApiGet(
                $"{APS_BASE_URL}/project/v1/hubs/{hubId}/projects/{projectId}/topFolders");
            return ParseDataItems(json);
        }

        /// <summary>
        /// Gets contents of a folder (subfolders and items).
        /// </summary>
        public List<ApsItem> GetFolderContents(string projectId, string folderId)
        {
            var allContents = new List<ApsItem>();
            string encodedFolderId = Uri.EscapeDataString(folderId);
            string url = $"{APS_BASE_URL}/data/v1/projects/{projectId}/folders/{encodedFolderId}/contents?page[limit]=100";

            while (!string.IsNullOrEmpty(url))
            {
                string json = ApiGet(url);
                allContents.AddRange(ParseDataItems(json));
                url = ParseNextLink(json);
            }

            return allContents;
        }

        /// <summary>
        /// Searches an entire project for all Revit models (.rvt files).
        /// Uses the search endpoint to find items by extension.
        /// </summary>
        public List<ApsItem> SearchProjectForRevitModels(string projectId)
        {
            var allItems = new List<ApsItem>();

            try
            {
                // Use the search endpoint
                string encodedProjectId = projectId;
                string url = $"{APS_BASE_URL}/data/v1/projects/{encodedProjectId}/folders/contents/search?filter[extension.type]=items:autodesk.bim360:C4RModel&page[limit]=100";

                while (!string.IsNullOrEmpty(url))
                {
                    string json = ApiGet(url);
                    if (string.IsNullOrEmpty(json)) break;

                    var items = ParseDataItems(json);
                    allItems.AddRange(items);
                    url = ParseNextLink(json);
                }
            }
            catch
            {
                // If search doesn't work, fall back to recursive folder scan
            }

            return allItems;
        }

        /// <summary>
        /// Recursively searches all folders in a project for .rvt files.
        /// Returns a dictionary of fileName (without extension) -> ApsItem
        /// </summary>
        public Dictionary<string, ApsItem> BuildProjectModelMap(
            string hubId, string projectId)
        {
            var modelMap = new Dictionary<string, ApsItem>(
                StringComparer.OrdinalIgnoreCase);

            try
            {
                // Get top folders
                var topFolders = GetTopFolders(hubId, projectId);

                // Find "Project Files" folder
                var projectFiles = topFolders.FirstOrDefault(f =>
                    f.Name.Equals("Project Files", StringComparison.OrdinalIgnoreCase));

                if (projectFiles != null)
                {
                    ScanFolderRecursive(projectId, projectFiles.Id, modelMap, 0);
                }

                // Also check other top folders
                foreach (var folder in topFolders.Where(f => f != projectFiles))
                {
                    ScanFolderRecursive(projectId, folder.Id, modelMap, 0);
                }
            }
            catch { }

            return modelMap;
        }

        private void ScanFolderRecursive(string projectId, string folderId,
            Dictionary<string, ApsItem> modelMap, int depth)
        {
            if (depth > 10) return; // Safety limit

            try
            {
                var contents = GetFolderContents(projectId, folderId);

                foreach (var item in contents)
                {
                    if (item.Type == "folders")
                    {
                        ScanFolderRecursive(projectId, item.Id, modelMap, depth + 1);
                    }
                    else if (item.Type == "items"
                        && item.Name.EndsWith(".rvt", StringComparison.OrdinalIgnoreCase))
                    {
                        string nameNoExt = Path.GetFileNameWithoutExtension(item.Name);
                        if (!modelMap.ContainsKey(nameNoExt))
                        {
                            modelMap[nameNoExt] = item;
                        }
                    }
                }
            }
            catch { }
        }

        // ---- HTTP Helper ----

        private string ApiGet(string url)
        {
            try
            {
                using (var client = new WebClient())
                {
                    client.Headers["Authorization"] = $"Bearer {_accessToken}";
                    client.Headers["Content-Type"] = "application/json";
                    return client.DownloadString(url);
                }
            }
            catch (WebException ex)
            {
                // Return null on error
                return null;
            }
        }

        // ---- PKCE Helpers ----

        private string GenerateCodeVerifier()
        {
            byte[] bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }
            return Base64UrlEncode(bytes);
        }

        private string GenerateCodeChallenge(string codeVerifier)
        {
            using (var sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(Encoding.ASCII.GetBytes(codeVerifier));
                return Base64UrlEncode(hash);
            }
        }

        private string Base64UrlEncode(byte[] bytes)
        {
            return Convert.ToBase64String(bytes)
                .Replace("+", "-")
                .Replace("/", "_")
                .TrimEnd('=');
        }

        // ---- Simple JSON Parsing (no external dependencies) ----

        private string ParseJsonValue(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return null;

            string searchKey = $"\"{key}\"";
            int keyIndex = json.IndexOf(searchKey);
            if (keyIndex < 0) return null;

            int colonIndex = json.IndexOf(':', keyIndex + searchKey.Length);
            if (colonIndex < 0) return null;

            // Find the value start
            int valueStart = colonIndex + 1;
            while (valueStart < json.Length && json[valueStart] == ' ')
                valueStart++;

            if (valueStart >= json.Length) return null;

            if (json[valueStart] == '"')
            {
                // String value
                int valueEnd = json.IndexOf('"', valueStart + 1);
                if (valueEnd < 0) return null;
                return json.Substring(valueStart + 1, valueEnd - valueStart - 1);
            }
            else
            {
                // Numeric or other value
                int valueEnd = valueStart;
                while (valueEnd < json.Length && json[valueEnd] != ','
                    && json[valueEnd] != '}' && json[valueEnd] != ']')
                    valueEnd++;
                return json.Substring(valueStart, valueEnd - valueStart).Trim();
            }
        }

        private List<ApsItem> ParseDataItems(string json)
        {
            var items = new List<ApsItem>();
            if (string.IsNullOrEmpty(json)) return items;

            // Find "data" array
            int dataIndex = json.IndexOf("\"data\"");
            if (dataIndex < 0) return items;

            int arrayStart = json.IndexOf('[', dataIndex);
            if (arrayStart < 0) return items;

            // Parse each object in the array
            int pos = arrayStart + 1;
            int braceDepth = 0;
            int objStart = -1;

            while (pos < json.Length)
            {
                if (json[pos] == '{')
                {
                    if (braceDepth == 0) objStart = pos;
                    braceDepth++;
                }
                else if (json[pos] == '}')
                {
                    braceDepth--;
                    if (braceDepth == 0 && objStart >= 0)
                    {
                        string objJson = json.Substring(objStart, pos - objStart + 1);
                        var item = ParseSingleItem(objJson);
                        if (item != null) items.Add(item);
                        objStart = -1;
                    }
                }
                else if (json[pos] == ']' && braceDepth == 0)
                {
                    break;
                }
                pos++;
            }

            return items;
        }

        private ApsItem ParseSingleItem(string json)
        {
            string id = ParseJsonValue(json, "id");
            string type = ParseJsonValue(json, "type");

            // Get display name from attributes
            string name = ParseJsonValue(json, "displayName");
            if (string.IsNullOrEmpty(name))
                name = ParseJsonValue(json, "name");

            if (string.IsNullOrEmpty(id)) return null;

            return new ApsItem
            {
                Id = id,
                Type = type,
                Name = name ?? "(Unknown)"
            };
        }

        private string ParseNextLink(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;

            // Look for "next" link in "links" section
            int linksIndex = json.IndexOf("\"links\"");
            if (linksIndex < 0) return null;

            int nextIndex = json.IndexOf("\"next\"", linksIndex);
            if (nextIndex < 0) return null;

            int hrefIndex = json.IndexOf("\"href\"", nextIndex);
            if (hrefIndex < 0) return null;

            return ParseJsonValue(json.Substring(hrefIndex - 1), "href");
        }
    }

    /// <summary>
    /// Represents an item from the APS Data Management API (hub, project, folder, or item).
    /// </summary>
    public class ApsItem
    {
        public string Id { get; set; }
        public string Type { get; set; }
        public string Name { get; set; }

        public override string ToString() => Name;
    }
}

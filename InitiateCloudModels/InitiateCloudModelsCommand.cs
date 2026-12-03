using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using InitiateCloudModels.Services;

namespace InitiateCloudModels
{
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class InitiateCloudModelsCommand : IExternalCommand
    {
        private static ApsService _apsService;

        public Result Execute(
            ExternalCommandData commandData,
            ref string message,
            ElementSet elements)
        {
            UIApplication uiApp = commandData.Application;

            try
            {
                // Step 1: Detect cloud destination from open cloud model
                Guid accountId = Guid.Empty;
                Guid projectId = Guid.Empty;
                string folderId = null;
                string detectedInfo = null;
                string region = null;
                string hubId = null;
                string dmProjectId = null;

                foreach (Document doc in uiApp.Application.Documents)
                {
                    if (doc.IsModelInCloud)
                    {
                        try
                        {
                            hubId = doc.GetHubId();
                            dmProjectId = doc.GetProjectId();
                            string docFolderId = doc.GetCloudFolderId(true);

                            if (!string.IsNullOrEmpty(hubId)
                                && !string.IsNullOrEmpty(dmProjectId)
                                && !string.IsNullOrEmpty(docFolderId))
                            {
                                string accountStr = hubId;
                                if (accountStr.StartsWith("b."))
                                    accountStr = accountStr.Substring(2);
                                if (Guid.TryParse(accountStr, out Guid accGuid))
                                    accountId = accGuid;

                                string projStr = dmProjectId;
                                if (projStr.StartsWith("b."))
                                    projStr = projStr.Substring(2);
                                if (Guid.TryParse(projStr, out Guid projGuid))
                                    projectId = projGuid;

                                folderId = docFolderId;

                                try { region = doc.GetCloudModelPath().Region; }
                                catch { region = "US"; }

                                detectedInfo = $"Detected from: {doc.Title}\n"
                                    + $"Account: {hubId}\n"
                                    + $"Project: {dmProjectId}\n"
                                    + $"Folder: {folderId}";
                                break;
                            }
                        }
                        catch { }
                    }
                }

                // Step 2: Show file picker
                using (var form = new UI.FilePickerForm(detectedInfo, accountId, folderId,
                    hubId, dmProjectId, _apsService))
                {
                    form.ShowDialog();
                    if (form.DialogResult != System.Windows.Forms.DialogResult.OK)
                        return Result.Cancelled;

                    List<string> filePaths = form.SelectedFiles;
                    accountId = form.AccountId;
                    projectId = form.ProjectId != Guid.Empty ? form.ProjectId : projectId;
                    folderId = !string.IsNullOrEmpty(form.FolderId) ? form.FolderId : folderId;
                    bool reloadLinks = form.ReloadLinks;

                    // Update hubId/dmProjectId if set by folder browser
                    if (!string.IsNullOrEmpty(form.HubId))
                        hubId = form.HubId;
                    if (!string.IsNullOrEmpty(form.DmProjectId))
                        dmProjectId = form.DmProjectId;

                    // Capture APS service from form (reuse for link reloading)
                    if (form.ApsServiceInstance != null && form.ApsServiceInstance.IsAuthenticated)
                        _apsService = form.ApsServiceInstance;

                    if (filePaths == null || filePaths.Count == 0)
                        return Result.Cancelled;

                    if (accountId == Guid.Empty || projectId == Guid.Empty
                        || string.IsNullOrEmpty(folderId))
                    {
                        TaskDialog.Show("Initiate Cloud Models",
                            "Missing required cloud destination info.\n\n"
                            + "Make sure you have a cloud model open from the target project,\n"
                            + "or enter the IDs manually.");
                        return Result.Failed;
                    }

                    if (string.IsNullOrEmpty(region))
                        region = "US";

                    // Step 3: Register failure handler
                    uiApp.Application.FailuresProcessing += FailuresProcessing;
                    uiApp.DialogBoxShowing += DialogBoxShowing;

                    // Step 4: Initiate all files and track cloud model info
                    var cloudModelMap = new Dictionary<string, ModelPath>(
                        StringComparer.OrdinalIgnoreCase);

                    var results = new List<ModelProcessingResult>();
                    var progressForm = new UI.ProgressForm(filePaths.Count);
                    progressForm.Show();

                    for (int i = 0; i < filePaths.Count; i++)
                    {
                        string filePath = filePaths[i];
                        string fileName = Path.GetFileNameWithoutExtension(filePath);
                        progressForm.UpdateProgress(i + 1, filePaths.Count,
                            $"Initiating: {Path.GetFileName(filePath)}");

                        var result = InitiateModelToCloud(uiApp, filePath,
                            accountId, projectId, folderId, region);
                        results.Add(result);

                        if (result.Success && result.CloudProjectGuid != Guid.Empty
                            && result.CloudModelGuid != Guid.Empty)
                        {
                            try
                            {
                                ModelPath cloudPath = ModelPathUtils
                                    .ConvertCloudGUIDsToCloudPath(
                                        region, result.CloudProjectGuid,
                                        result.CloudModelGuid);
                                cloudModelMap[fileName] = cloudPath;
                            }
                            catch { }
                        }
                    }

                    progressForm.Close();
                    progressForm.Dispose();

                    // Step 5: Build project-wide model map via APS and reload links
                    int linksReloaded = 0;
                    int linksFailed = 0;
                    int modelsWithLinks = 0;

                    if (reloadLinks && cloudModelMap.Count > 0)
                    {
                        // Build project-wide model map via APS
                        BuildProjectWideModelMap(cloudModelMap, hubId, dmProjectId, region);

                        // Get only the successfully initiated models for link reloading
                        var initiatedModels = new Dictionary<string, ModelPath>(
                            StringComparer.OrdinalIgnoreCase);
                        foreach (var kvp in cloudModelMap)
                        {
                            if (results.Any(r => r.Success
                                && Path.GetFileNameWithoutExtension(r.FilePath)
                                    .Equals(kvp.Key, StringComparison.OrdinalIgnoreCase)))
                            {
                                initiatedModels[kvp.Key] = kvp.Value;
                            }
                        }

                        if (initiatedModels.Count > 0)
                        {
                            var linkProgressForm = new UI.ProgressForm(initiatedModels.Count);
                            linkProgressForm.Show();

                            int modelIndex = 0;
                            foreach (var kvp in initiatedModels)
                            {
                                modelIndex++;
                                linkProgressForm.UpdateProgress(modelIndex, initiatedModels.Count,
                                    $"Reloading links in: {kvp.Key}");

                                try
                                {
                                    var linkResult = ReloadLinksInCloudModel(
                                        uiApp, kvp.Value, cloudModelMap, kvp.Key);

                                    linksReloaded += linkResult.Item1;
                                    linksFailed += linkResult.Item2;
                                    if (linkResult.Item1 > 0 || linkResult.Item2 > 0)
                                        modelsWithLinks++;
                                }
                                catch { linksFailed++; }
                            }

                            linkProgressForm.Close();
                            linkProgressForm.Dispose();
                        }
                    }

                    // Unregister failure handler
                    uiApp.Application.FailuresProcessing -= FailuresProcessing;
                    uiApp.DialogBoxShowing -= DialogBoxShowing;

                    ShowResultsSummary(results, linksReloaded, linksFailed, modelsWithLinks);
                }

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                TaskDialog.Show("Error",
                    $"An error occurred:\n\n{ex.Message}\n\n{ex.StackTrace}");
                return Result.Failed;
            }
        }

        /// <summary>
        /// Uses APS to scan the entire ACC project and add all .rvt models
        /// to the cloudModelMap (keyed by filename without extension).
        /// </summary>
        private void BuildProjectWideModelMap(
            Dictionary<string, ModelPath> cloudModelMap,
            string hubId, string dmProjectId, string region)
        {
            if (string.IsNullOrEmpty(hubId) || string.IsNullOrEmpty(dmProjectId))
                return;

            try
            {
                // Ensure APS is authenticated
                if (_apsService == null || !_apsService.IsAuthenticated)
                {
                    string clientId = ConfigManager.GetClientId();

                    if (string.IsNullOrEmpty(clientId))
                    {
                        // Ask for Client ID
                        clientId = Microsoft.VisualBasic.Interaction.InputBox(
                            "To search the entire ACC project for linked models,\n"
                            + "enter your APS Client ID.\n\n"
                            + "This is saved locally and only needed once.",
                            "APS Configuration",
                            "");

                        if (string.IsNullOrEmpty(clientId))
                            return; // Skip APS scanning

                        ConfigManager.SaveClientId(clientId.Trim());
                        clientId = clientId.Trim();
                    }

                    _apsService = new ApsService(clientId);

                    if (!_apsService.Authenticate())
                    {
                        TaskDialog.Show("APS Authentication",
                            "Authentication failed or was cancelled.\n"
                            + "Link reloading will only match models from this batch.");
                        return;
                    }
                }

                // Scan the project for all .rvt files
                var projectModelMap = _apsService.BuildProjectModelMap(hubId, dmProjectId);

                // For each model found, get its version details to extract model GUID
                foreach (var kvp in projectModelMap)
                {
                    // Skip if we already have this model from our batch
                    if (cloudModelMap.ContainsKey(kvp.Key))
                        continue;

                    try
                    {
                        // The item ID from APS can be used to get the model's tip version
                        // which contains the cloud model GUID
                        string itemId = kvp.Value.Id;
                        var modelInfo = GetCloudModelGuidFromItem(
                            dmProjectId, itemId, region);

                        if (modelInfo != null)
                        {
                            cloudModelMap[kvp.Key] = modelInfo;
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        /// <summary>
        /// Gets the cloud ModelPath for an APS item by fetching its tip version
        /// and extracting projectGuid and modelGuid from extension data.
        /// See: https://aps.autodesk.com/blog/accessing-bim-360-design-models-revit
        /// </summary>
        private ModelPath GetCloudModelGuidFromItem(
            string dmProjectId, string itemId, string region)
        {
            try
            {
                // Get the item's tip (latest version)
                string encodedItemId = Uri.EscapeDataString(itemId);
                string tipJson = ApiGet(
                    $"https://developer.api.autodesk.com/data/v1/projects/{dmProjectId}/items/{encodedItemId}/tip");

                if (string.IsNullOrEmpty(tipJson))
                    return null;

                // For C4R models, the tip version contains:
                //   attributes.extension.data.projectGuid
                //   attributes.extension.data.modelGuid
                string projectGuidStr = ParseJsonValueNested(tipJson, "projectGuid");
                string modelGuidStr = ParseJsonValueNested(tipJson, "modelGuid");

                if (string.IsNullOrEmpty(projectGuidStr) || string.IsNullOrEmpty(modelGuidStr))
                    return null;

                if (!Guid.TryParse(projectGuidStr, out Guid projectGuid))
                    return null;

                if (!Guid.TryParse(modelGuidStr, out Guid modelGuid))
                    return null;

                return ModelPathUtils.ConvertCloudGUIDsToCloudPath(
                    region, projectGuid, modelGuid);
            }
            catch { }

            return null;
        }

        private string ApiGet(string url)
        {
            if (_apsService == null || !_apsService.IsAuthenticated)
                return null;

            try
            {
                using (var client = new System.Net.WebClient())
                {
                    // Use reflection to get the token from ApsService
                    var tokenField = _apsService.GetType()
                        .GetField("_accessToken",
                            System.Reflection.BindingFlags.NonPublic
                            | System.Reflection.BindingFlags.Instance);
                    string token = tokenField?.GetValue(_apsService) as string;

                    if (string.IsNullOrEmpty(token)) return null;

                    client.Headers["Authorization"] = $"Bearer {token}";
                    client.Headers["Content-Type"] = "application/json";
                    return client.DownloadString(url);
                }
            }
            catch { return null; }
        }

        private string ParseJsonValueNested(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return null;

            string searchKey = $"\"{key}\"";
            int keyIndex = json.IndexOf(searchKey);
            if (keyIndex < 0) return null;

            int colonIndex = json.IndexOf(':', keyIndex + searchKey.Length);
            if (colonIndex < 0) return null;

            int valueStart = colonIndex + 1;
            while (valueStart < json.Length && (json[valueStart] == ' ' || json[valueStart] == '\n'))
                valueStart++;

            if (valueStart >= json.Length) return null;

            if (json[valueStart] == '"')
            {
                int valueEnd = json.IndexOf('"', valueStart + 1);
                if (valueEnd < 0) return null;
                return json.Substring(valueStart + 1, valueEnd - valueStart - 1);
            }

            return null;
        }

        private void FailuresProcessing(object sender, FailuresProcessingEventArgs e)
        {
            FailuresAccessor fa = e.GetFailuresAccessor();

            var failures = fa.GetFailureMessages();
            foreach (var failure in failures)
            {
                if (failure.GetSeverity() == FailureSeverity.Warning)
                {
                    fa.DeleteWarning(failure);
                }
                else
                {
                    try { fa.ResolveFailure(failure); }
                    catch { fa.DeleteWarning(failure); }
                }
            }

            e.SetProcessingResult(FailureProcessingResult.Continue);
        }

        // Auto-dismisses TaskDialog prompts that appear while opening models,
        // such as the DWG "nothing in paper space, show model space instead?" question.
        private void DialogBoxShowing(object sender, DialogBoxShowingEventArgs e)
        {
            if (e is TaskDialogShowingEventArgs tdArgs)
            {
                tdArgs.OverrideResult((int)TaskDialogResult.Yes);
            }
            else
            {
                e.OverrideResult(1); // IDOK / IDYES for standard message boxes
            }
        }

        private ModelProcessingResult InitiateModelToCloud(
            UIApplication uiApp,
            string localFilePath,
            Guid accountId,
            Guid projectId,
            string folderId,
            string region)
        {
            var result = new ModelProcessingResult
            {
                FileName = Path.GetFileName(localFilePath),
                FilePath = localFilePath
            };

            Document doc = null;

            try
            {
                if (!File.Exists(localFilePath))
                {
                    result.Success = false;
                    result.Message = "File not found.";
                    return result;
                }

                var openOptions = new OpenOptions();
                openOptions.DetachFromCentralOption =
                    DetachFromCentralOption.DetachAndPreserveWorksets;

                ModelPath modelPath = ModelPathUtils
                    .ConvertUserVisiblePathToModelPath(localFilePath);

                doc = uiApp.Application.OpenDocumentFile(modelPath, openOptions);

                if (doc == null)
                {
                    result.Success = false;
                    result.Message = "Failed to open document.";
                    return result;
                }

                doc.SaveAsCloudModel(accountId, projectId, folderId,
                    Path.GetFileNameWithoutExtension(localFilePath));

                try
                {
                    if (doc.IsModelInCloud)
                    {
                        ModelPath cloudPath = doc.GetCloudModelPath();
                        result.CloudProjectGuid = cloudPath.GetProjectGUID();
                        result.CloudModelGuid = cloudPath.GetModelGUID();
                        result.Region = region;
                    }
                }
                catch { }

                result.Success = true;
                result.Message = "Successfully initiated as cloud model.";
            }
            catch (Autodesk.Revit.Exceptions.InvalidOperationException opEx)
            {
                result.Success = false;
                result.Message = $"Invalid operation: {opEx.Message}";
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = $"Error: {ex.Message}";
            }
            finally
            {
                if (doc != null && doc.IsValidObject)
                    doc.Close(false);
            }

            return result;
        }

        private Tuple<int, int> ReloadLinksInCloudModel(
            UIApplication uiApp,
            ModelPath cloudModelPath,
            Dictionary<string, ModelPath> cloudModelMap,
            string currentModelName)
        {
            int reloaded = 0;
            int failed = 0;
            Document doc = null;

            try
            {
                var openOptions = new OpenOptions();
                doc = uiApp.Application.OpenDocumentFile(cloudModelPath, openOptions);

                if (doc == null)
                    return Tuple.Create(0, 0);

                var linkTypes = new FilteredElementCollector(doc)
                    .OfClass(typeof(RevitLinkType))
                    .Cast<RevitLinkType>()
                    .ToList();

                if (linkTypes.Count == 0)
                {
                    doc.Close(false);
                    return Tuple.Create(0, 0);
                }

                bool anyReloaded = false;

                foreach (RevitLinkType linkType in linkTypes)
                {
                    try
                    {
                        string linkName = linkType.Name;

                        if (!string.IsNullOrEmpty(linkName))
                        {
                            if (linkName.EndsWith(".rvt", StringComparison.OrdinalIgnoreCase))
                                linkName = linkName.Substring(0, linkName.Length - 4);

                            int colonIndex = linkName.IndexOf(" : ");
                            if (colonIndex > 0)
                                linkName = linkName.Substring(0, colonIndex);
                        }

                        if (string.IsNullOrEmpty(linkName))
                            continue;

                        if (linkName.Equals(currentModelName, StringComparison.OrdinalIgnoreCase))
                            continue;

                        // Search the full project model map (batch + APS discovered)
                        if (cloudModelMap.TryGetValue(linkName, out ModelPath targetCloudPath))
                        {
                            var loadResult = linkType.LoadFrom(
                                targetCloudPath, new WorksetConfiguration());

                            if (loadResult.LoadResult == LinkLoadResultType.LinkLoaded)
                            {
                                reloaded++;
                                anyReloaded = true;
                            }
                            else
                            {
                                failed++;
                            }
                        }
                    }
                    catch (Exception)
                    {
                        failed++;
                    }
                }

                if (anyReloaded)
                {
                    try
                    {
                        if (doc.IsWorkshared)
                        {
                            var swcOptions = new SynchronizeWithCentralOptions();
                            var relinquishOptions = new RelinquishOptions(true);
                            swcOptions.SetRelinquishOptions(relinquishOptions);
                            doc.SynchronizeWithCentral(
                                new TransactWithCentralOptions(), swcOptions);
                        }
                        else
                        {
                            doc.SaveCloudModel();
                        }
                    }
                    catch { }
                }
            }
            catch (Exception)
            {
                failed++;
            }
            finally
            {
                if (doc != null && doc.IsValidObject)
                    doc.Close(false);
            }

            return Tuple.Create(reloaded, failed);
        }

        private void ShowResultsSummary(
            List<ModelProcessingResult> results,
            int linksReloaded, int linksFailed, int modelsWithLinks)
        {
            int succeeded = results.Count(r => r.Success);
            int failed = results.Count(r => !r.Success);

            string summary = $"Cloud Model Initiation\n\n"
                + $"Total Files: {results.Count}\n"
                + $"Succeeded: {succeeded}\n"
                + $"Failed: {failed}\n";

            if (linksReloaded > 0 || linksFailed > 0)
            {
                summary += $"\nLink Reloading\n\n"
                    + $"Models with links: {modelsWithLinks}\n"
                    + $"Links reloaded: {linksReloaded}\n"
                    + $"Links failed: {linksFailed}\n";
            }

            if (failed > 0)
            {
                summary += "\n--- Failed Files ---\n";
                foreach (var r in results.Where(r => !r.Success))
                    summary += $"\n{r.FileName}: {r.Message}";
            }

            TaskDialog td = new TaskDialog("Initiate Cloud Models - Results");
            td.MainInstruction = $"{succeeded} of {results.Count} models initiated successfully.";

            if (linksReloaded > 0)
                td.MainInstruction += $" {linksReloaded} links reloaded.";

            td.MainContent = summary;
            td.MainIcon = (failed > 0 || linksFailed > 0)
                ? TaskDialogIcon.TaskDialogIconWarning
                : TaskDialogIcon.TaskDialogIconNone;
            td.Show();
        }
    }

    public class ModelProcessingResult
    {
        public string FileName { get; set; }
        public string FilePath { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; }
        public Guid CloudProjectGuid { get; set; }
        public Guid CloudModelGuid { get; set; }
        public string Region { get; set; }
    }
}

using System;
using System.IO;

namespace InitiateCloudModels.Services
{
    /// <summary>
    /// Manages persistent configuration (Client ID, etc.)
    /// stored in the user's AppData folder.
    /// </summary>
    public static class ConfigManager
    {
        private static readonly string ConfigDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "VertivBIMTools");
        private static readonly string ConfigFile = Path.Combine(ConfigDir, "config.txt");

        public static string GetClientId()
        {
            try
            {
                if (File.Exists(ConfigFile))
                {
                    foreach (var line in File.ReadAllLines(ConfigFile))
                    {
                        if (line.StartsWith("ClientId="))
                            return line.Substring("ClientId=".Length).Trim();
                    }
                }
            }
            catch { }
            return null;
        }

        public static void SaveClientId(string clientId)
        {
            try
            {
                if (!Directory.Exists(ConfigDir))
                    Directory.CreateDirectory(ConfigDir);

                // Read existing config or start fresh
                var lines = new System.Collections.Generic.List<string>();
                bool found = false;

                if (File.Exists(ConfigFile))
                {
                    foreach (var line in File.ReadAllLines(ConfigFile))
                    {
                        if (line.StartsWith("ClientId="))
                        {
                            lines.Add($"ClientId={clientId}");
                            found = true;
                        }
                        else
                        {
                            lines.Add(line);
                        }
                    }
                }

                if (!found)
                    lines.Add($"ClientId={clientId}");

                File.WriteAllLines(ConfigFile, lines);
            }
            catch { }
        }
    }
}

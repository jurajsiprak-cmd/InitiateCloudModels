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
using InitiateCloudModels.UI;

namespace InitiateCloudModels
{
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class BatchReloadLinksCommand : IExternalCommand
    {
        private static ApsService _apsService;

        public Result Execute(
            ExternalCommandData commandData,
            ref string message,
            ElementSet elements)
        {
            UIApplication uiApp = commandData.Application;
            Document doc = commandData.Application.ActiveUIDocument?.Document;

            try
            {
                // Step 1: Validate active document
                if (doc == null)
                {
                    TaskDialog.Show("Reload Links", "No active document. Please open a model first.");
                    return Result.Failed;
                }

                if (!doc.IsModelInCloud)
                {
                    TaskDialog.Show("Reload Links",
                        "The active model is not a cloud model.\n"
                        + "Please open a cloud model to reload its links.");
                    return Result.Failed;
                }

                string modelName = doc.Title;

                // Step 2: Get all Revit links in the active document
                var linkTypes = new FilteredElementCollector(doc)
                    .OfClass(typeof(RevitLinkType))
                    .Cast<RevitLinkType>()
                    .ToList();

                if (linkTypes.Count == 0)
                {
                    TaskDialog.Show("Reload Links",
                        "The active model has no Revit links.");
                    return Result.Succeeded;
                }

                // Build link info list
                var links = new List<LinkInfo>();
                foreach (var linkType in linkTypes)
                {
                    string linkName = linkType.Name;
                    bool isLoaded = linkType.GetLinkedFileStatus() == LinkedFileStatus.Loaded;

                    // Get current path
                    string currentPath = "";
                    try
                    {
                        var extRef = linkType.GetExternalFileReference();
                        if (extRef != null)
                        {
                            var modelPath = extRef.GetAbsolutePath();
                            if (modelPath != null)
                            {
                                if (modelPath.CloudPath)
                                {
                                    currentPath = "Cloud: " + modelPath.ToString();
                                }
                                else
                                {
                                    currentPath = ModelPathUtils
                                        .ConvertModelPathToUserVisiblePath(modelPath);
                                }
                            }
                        }
                    }
                    catch
                    {
                        currentPath = "(unable to read path)";
                    }

                    links.Add(new LinkInfo
                    {
                        Name = linkName,
                        IsLoaded = isLoaded,
                        CurrentPath = currentPath,
                        ElementId = linkType.Id.IntegerValue
                    });
                }

                // Step 3: Authenticate with APS and build project model map
                string hubId = null;
                string dmProjectId = null;
                string region = null;

                try
                {
                    hubId = doc.GetHubId();
                    dmProjectId = doc.GetProjectId();
                    region = doc.GetCloudModelPath().Region;
                }
                catch
                {
                    region = "US";
                }

                // Ensure APS is authenticated
                if (_apsService == null || !_apsService.IsAuthenticated)
                {
                    string clientId = ConfigManager.GetClientId();

                    if (string.IsNullOrEmpty(clientId))
                    {
                        clientId = Microsoft.VisualBasic.Interaction.InputBox(
                            "Enter your APS Client ID to search the ACC project.\n\n"
                            + "This is saved locally and only needed once.",
                            "APS Configuration", "");

                        if (string.IsNullOrEmpty(clientId))
                        {
                            TaskDialog.Show("Reload Links",
                                "APS Client ID is required to search the project for models.");
                            return Result.Cancelled;
                        }

                        ConfigManager.SaveClientId(clientId.Trim());
                        clientId = clientId.Trim();
                    }

                    _apsService = new ApsService(clientId);

                    if (!_apsService.Authenticate())
                    {
                        TaskDialog.Show("Reload Links",
                            "Authentication failed or was cancelled.");
                        return Result.Cancelled;
                    }
                }

                // Build project-wide model map
                var projectModelMap = new Dictionary<string, ModelPath>(
                    StringComparer.OrdinalIgnoreCase);

                if (!string.IsNullOrEmpty(hubId) && !string.IsNullOrEmpty(dmProjectId))
                {
                    var progressForm = new ProgressForm(1);
                    progressForm.Show();
                    progressForm.UpdateProgress(1, 1, "Scanning ACC project for models...");

                    try
                    {
                        var apsItemMap = _apsService.BuildProjectModelMap(hubId, dmProjectId);

                        // Convert APS items to cloud ModelPaths
                        foreach (var kvp in apsItemMap)
                        {
                            try
                            {
                                var cloudPath = GetCloudModelPathFromItem(
                                    dmProjectId, kvp.Value.Id, region);

                                if (cloudPath != null)
                                    projectModelMap[kvp.Key] = cloudPath;
                            }
                            catch { }
                        }
                    }
                    catch { }

                    progressForm.Close();
                    progressForm.Dispose();
                }

                // Step 4: Show the reload links form
                using (var form = new ReloadLinksForm(links, modelName,
                    _apsService, projectModelMap))
                {
                    form.ShowDialog();

                    if (form.DialogResult != System.Windows.Forms.DialogResult.OK)
                        return Result.Cancelled;

                    if (form.ApsServiceInstance != null)
                        _apsService = form.ApsServiceInstance;

                    var reloadActions = form.ReloadActions;

                    if (reloadActions.Count == 0)
                        return Result.Cancelled;

                    // Step 5: Register failure handler
                    uiApp.Application.FailuresProcessing += FailuresProcessing;
                    uiApp.DialogBoxShowing += DialogBoxShowing;

                    // Step 6: Reload the selected links
                    int reloaded = 0;
                    int failed = 0;

                    var reloadProgress = new ProgressForm(reloadActions.Count);
                    reloadProgress.Show();

                    foreach (var action in reloadActions)
                    {
                        reloadProgress.UpdateProgress(reloaded + failed + 1,
                            reloadActions.Count,
                            $"Reloading: {action.LinkName}");

                        try
                        {
                            var linkTypeId = new ElementId(action.LinkElementId);
                            var linkType = doc.GetElement(linkTypeId) as RevitLinkType;

                            if (linkType != null)
                            {
                                var loadResult = linkType.LoadFrom(
                                    action.TargetCloudPath, new WorksetConfiguration());

                                if (loadResult.LoadResult == LinkLoadResultType.LinkLoaded)
                                    reloaded++;
                                else
                                    failed++;
                            }
                            else
                            {
                                failed++;
                            }
                        }
                        catch
                        {
                            failed++;
                        }
                    }

                    reloadProgress.Close();
                    reloadProgress.Dispose();

                    // Step 7: Sync
                    if (reloaded > 0)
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

                    // Unregister failure handler
                    uiApp.Application.FailuresProcessing -= FailuresProcessing;
                    uiApp.DialogBoxShowing -= DialogBoxShowing;

                    // Step 8: Show results
                    TaskDialog td = new TaskDialog("Reload Links - Results");
                    td.MainInstruction = $"{reloaded} of {reloadActions.Count} links reloaded successfully.";
                    td.MainContent = $"Reloaded: {reloaded}\nFailed: {failed}";
                    td.MainIcon = failed > 0 ? TaskDialogIcon.TaskDialogIconWarning
                                             : TaskDialogIcon.TaskDialogIconNone;
                    td.Show();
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

        private ModelPath GetCloudModelPathFromItem(
            string dmProjectId, string itemId, string region)
        {
            try
            {
                string encodedItemId = Uri.EscapeDataString(itemId);

                // Use reflection to access APS service token
                var tokenField = _apsService.GetType()
                    .GetField("_accessToken",
                        System.Reflection.BindingFlags.NonPublic
                        | System.Reflection.BindingFlags.Instance);
                string token = tokenField?.GetValue(_apsService) as string;

                if (string.IsNullOrEmpty(token)) return null;

                using (var client = new System.Net.WebClient())
                {
                    client.Headers["Authorization"] = $"Bearer {token}";
                    client.Headers["Content-Type"] = "application/json";

                    string tipJson = client.DownloadString(
                        $"https://developer.api.autodesk.com/data/v1/projects/{dmProjectId}/items/{encodedItemId}/tip");

                    // Extract projectGuid and modelGuid from extension data
                    string projectGuidStr = ParseJsonValue(tipJson, "projectGuid");
                    string modelGuidStr = ParseJsonValue(tipJson, "modelGuid");

                    if (string.IsNullOrEmpty(projectGuidStr) || string.IsNullOrEmpty(modelGuidStr))
                        return null;

                    if (!Guid.TryParse(projectGuidStr, out Guid projectGuid))
                        return null;
                    if (!Guid.TryParse(modelGuidStr, out Guid modelGuid))
                        return null;

                    return ModelPathUtils.ConvertCloudGUIDsToCloudPath(
                        region ?? "US", projectGuid, modelGuid);
                }
            }
            catch { }
            return null;
        }

        private string ParseJsonValue(string json, string key)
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
                    fa.DeleteWarning(failure);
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
    }
}

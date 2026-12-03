using System;
using System.Reflection;
using Autodesk.Revit.UI;

namespace InitiateCloudModels
{
    public class App : IExternalApplication
    {
        public Result OnStartup(UIControlledApplication application)
        {
            try
            {
                string tabName = "Cloud Tools";
                try { application.CreateRibbonTab(tabName); }
                catch { /* Tab may already exist */ }

                RibbonPanel panel = application.CreateRibbonPanel(tabName, "Cloud Models");
                string assemblyPath = Assembly.GetExecutingAssembly().Location;

                var buttonData = new PushButtonData(
                    "InitiateCloudModels",
                    "Initiate\nCloud Models",
                    assemblyPath,
                    "InitiateCloudModels.InitiateCloudModelsCommand");

                buttonData.ToolTip = "Batch initiate local Revit models as cloud models in ACC/BIM 360.";
                buttonData.LongDescription =
                    "Select multiple local .rvt files and initiate them as cloud workshared "
                    + "models in ACC or BIM 360. The first model uses Revit's native Save As "
                    + "Cloud Model dialog to pick the destination. All remaining models are "
                    + "automatically saved to the same location.";

                panel.AddItem(buttonData);

                // Add separator
                panel.AddSeparator();

                // Reload Links button
                var reloadButtonData = new PushButtonData(
                    "BatchReloadLinks",
                    "Reload\nLinks",
                    assemblyPath,
                    "InitiateCloudModels.BatchReloadLinksCommand");

                reloadButtonData.ToolTip = "Reload Revit links in the active model from the ACC project.";
                reloadButtonData.LongDescription =
                    "Scans the active cloud model for all Revit links, searches the entire "
                    + "ACC project for matching models by name, and lets you reload each link "
                    + "to point to the correct cloud version.";

                panel.AddItem(reloadButtonData);

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("Cloud Tools Startup Error", ex.Message);
                return Result.Failed;
            }
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            return Result.Succeeded;
        }
    }
}

using Autodesk.Revit.UI;
using System;
using System.Reflection;
using System.Linq;
using System.Windows.Media.Imaging;
using LookupTableEditor.Commands;

namespace LookupTableEditor;

public class Application : IExternalApplication
{
    public Result OnStartup(UIControlledApplication application)
    {
        var panel = application.GetRibbonPanels().FirstOrDefault(p => p.Name == "Nutson") ?? application.CreateRibbonPanel("Nutson");
        var data = new PushButtonData("LookupTableEditor", "LookupTableEditor", Assembly.GetExecutingAssembly().Location, typeof(LookupTableEditorCommand).FullName);
        var button = (PushButton)panel.AddItem(data);
        button.Image = new BitmapImage(new Uri("/LookupTableEditor;component/Resources/Icons/LookupTableEditor16.png", UriKind.Relative));
        button.LargeImage = new BitmapImage(new Uri("/LookupTableEditor;component/Resources/Icons/LookupTableEditor32.png", UriKind.Relative));
        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication application) => Result.Succeeded;
}

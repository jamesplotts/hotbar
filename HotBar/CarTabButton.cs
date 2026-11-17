using HarmonyLib;
using Model;
using UI.Builder;
using UI.CarInspector;

namespace HotBar
{
    // An Add Shortcut button on every car's Car tab, under Select and Follow.
    [HarmonyPatch(typeof(CarInspector), "PopulateCarPanel")]
    internal static class CarTabButton
    {
        private static void Postfix(UIPanelBuilder builder, Car ____car)
        {
            Car car = ____car;
            if (car == null)
                return;
            builder.Spacer(6f);
            builder.HStack(row =>
            {
                row.AddButton("Add Shortcut", () => AddShortcutWindow.Show(car))
                    .Tooltip("Add Shortcut", "Add this car to the HotBar list (the first of the top-right buttons), to jump the camera to it from anywhere.");
                row.Spacer(8f);
                row.AddLabel(() =>
                {
                    Shortcut s = Shortcuts.Find(car.id);
                    return s == null ? "" : "<color=#AAAAAA>On the HotBar as \"" + Shortcuts.Escape(s.label) + "\"</color>";
                }, UIPanelBuilder.Frequency.Periodic);
            });
        }
    }
}

using Railroader.Modding;

namespace HotBar
{
    // Entry point for Railroader's built-in mod loader (0.6+). This class must not
    // touch Harmony types: they only resolve after HarmonyResolver is installed.
    public sealed class ModEntry : IModEntryPoint, IWorldLifecycle
    {
        internal static IModLogger Log;

        public void OnModLoad(IModContext context)
        {
            Log = context.Log;
            HarmonyResolver.Install(context.ModDirectory);
            Shortcuts.Load(context.ModDirectory);
            Patcher.Patch(context.ModIdentifier);
            HotBarButton.Install();
        }

        public void OnModUnload()
        {
            AddShortcutWindow.CloseIfOpen();
            EditListWindow.CloseIfOpen();
            HotBarButton.Remove();
            Patcher.Unpatch();
            Log = null;
        }

        public void OnWorldLoad() => HotBarButton.WorldLoaded(true);

        public void OnWorldUnload()
        {
            AddShortcutWindow.CloseIfOpen();
            EditListWindow.CloseIfOpen();
            HotBarButton.WorldLoaded(false);
        }
    }
}

using System.Collections.Generic;
using Model;
using UI.Builder;
using UI.Windows;
using UnityEngine;

namespace HotBar
{
    // Edit List: reorder and delete the shortcuts.
    internal sealed class EditListWindow : BuilderWindowBase
    {
        private static EditListWindow _shared;

        public override string Identifier => "jamesplotts.hotbar.edit";

        protected override string Title => "HotBar Shortcuts";

        public override WindowConfig Config => WindowConfig.Resizable(new Vector2Int(420, 400), new Vector2Int(320, 200), Window.Position.UpperRight);

        public static void Open()
        {
            if (_shared == null)
            {
                WindowManager manager = WindowManager.Shared;
                if (manager == null)
                    return;
                _shared = manager.CreateWindowWithComponent<EditListWindow>();
                Shortcuts.Changed += () =>
                {
                    if (_shared != null && _shared.Window.IsShown)
                        _shared.RebuildPanel();
                };
            }
            _shared.Show();
        }

        public static void CloseIfOpen()
        {
            if (_shared != null && _shared.Window.IsShown)
                _shared.Window.CloseWindow();
        }

        protected override void BuildContent(UIPanelBuilder builder)
        {
            List<Shortcut> list = Shortcuts.Current;
            if (list.Count == 0)
            {
                builder.AddLabelEmptyState("No shortcuts yet. Select a car/loco and press Add Shortcut on its Car tab.");
                return;
            }
            builder.VScrollView(scroll =>
            {
                for (int i = 0; i < list.Count; i++)
                {
                    int index = i;
                    Shortcut s = list[i];
                    Where where = Shortcuts.Locate(s, out Car car);
                    string detail = where == Where.Gone ? "car not found"
                        : where == Where.OffMap ? car.DisplayName + ", off the railroad"
                        // The car's name only when the shortcut has one of its own.
                        : s.label == Shortcuts.Clean(car.DisplayName) ? "" : car.DisplayName;
                    scroll.HStack(row =>
                    {
                        row.AddLabel(Shortcuts.Escape(s.label) + "  <size=80%><color=#999999>" + Shortcuts.Escape(detail) + "</color></size>").FlexibleWidth();
                        row.AddButtonCompact("Up", () => Shortcuts.Move(index, -1)).Disable(index == 0);
                        row.AddButtonCompact("Down", () => Shortcuts.Move(index, 1)).Disable(index == list.Count - 1);
                        row.AddButtonCompact("Delete", () => Shortcuts.RemoveAt(index));
                    });
                }
            });
        }
    }
}

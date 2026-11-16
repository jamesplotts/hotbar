using Model;
using TMPro;
using UI.Builder;
using UI.Windows;
using UnityEngine;

namespace HotBar
{
    // "Add Shortcut": a name for the car, suggested from its reporting mark and number.
    internal sealed class AddShortcutWindow : BuilderWindowBase
    {
        private static AddShortcutWindow _shared;
        private static Car _car;
        private TMP_InputField _input;

        public override string Identifier => "jamesplotts.hotbar.add";

        protected override string Title => "Add Shortcut";

        public override WindowConfig Config => WindowConfig.AutoHeight(340, 100, 300, Window.Position.Center);

        public static void Show(Car car)
        {
            // The game destroys mod windows when a map unloads; make a new one when that's happened.
            if (_shared == null)
            {
                WindowManager manager = WindowManager.Shared;
                if (manager == null)
                    return;
                _shared = manager.CreateWindowWithComponent<AddShortcutWindow>();
            }
            _car = car;
            _shared.Show();
            _shared.FocusInput();
        }

        public static void CloseIfOpen()
        {
            if (_shared != null && _shared.Window.IsShown)
                _shared.Window.CloseWindow();
        }

        protected override void BuildContent(UIPanelBuilder builder)
        {
            Car car = _car;
            if (car == null)
            {
                builder.AddLabelEmptyState("Select a car/loco and press Add Shortcut.");
                return;
            }
            Shortcut existing = Shortcuts.Find(car.id);
            string suggestion = Shortcuts.Clean(existing?.label ?? car.DisplayName);
            _input = builder.AddInputField(suggestion, _ => { }, car.DisplayName, Shortcuts.MaxLabel).GetComponent<TMP_InputField>();
            _input.onSubmit.AddListener(_ => Add());
            if (existing != null)
                builder.AddLabel("<size=85%><color=#AAAAAA>Already on the HotBar; Add renames it.</color></size>");
            builder.Spacer(4f);
            builder.ButtonStrip(strip =>
            {
                strip.AddButton("Add", Add);
                strip.AddButton("Cancel", () => Window.CloseWindow());
            });
        }

        private void FocusInput()
        {
            if (_input == null)
                return;
            _input.Select();
            _input.ActivateInputField();
            _input.selectionAnchorPosition = 0;
            _input.selectionFocusPosition = _input.text.Length;
        }

        private void Add()
        {
            if (_car != null && _input != null)
                Shortcuts.Add(_car, _input.text);
            Window.CloseWindow();
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using Game.State;
using System.Linq;
using KeyValue.Runtime;
using Model;
using Newtonsoft.Json;
using UnityEngine;
using ValueType = KeyValue.Runtime.ValueType;

namespace HotBar
{
    internal enum Where
    {
        OnMap,
        // Sent off through an interchange; it keeps its id and comes back.
        OffMap,
        // Sold, scrapped, or never on this railroad.
        Gone,
    }

    internal sealed class Shortcut
    {
        public string carId;
        public string label;
    }

    // One railroad's list. Car ids belong to a railroad, so each railroad keeps its own.
    internal sealed class RailroadShortcuts
    {
        public string railroad;
        public List<Shortcut> shortcuts = new List<Shortcut>();
    }

    internal sealed class ShortcutFile
    {
        public List<RailroadShortcuts> railroads = new List<RailroadShortcuts>();
    }

    // The shortcuts are kept in the save itself, under "hotbar" in the game's own properties,
    // as a list of {carId, label}, so each save has its own list. Only the host can write those,
    // so a multiplayer guest keeps a list of their own in HotBar.json in the mod folder.
    // (Unity's JsonUtility writes "{}" for a mod's classes, so the file uses Newtonsoft.)
    internal static class Shortcuts
    {
        public const int MaxLabel = 20;
        private const string FileName = "HotBar.json";
        private const string SaveKey = "hotbar";

        private static string _path;
        private static ShortcutFile _file = new ShortcutFile();

        // Raised whenever the list changes, so the drop-down and windows can redraw.
        public static event Action Changed;

        public static void Load(string modDirectory)
        {
            _path = Path.Combine(modDirectory, FileName);
            try
            {
                if (File.Exists(_path))
                    _file = JsonConvert.DeserializeObject<ShortcutFile>(File.ReadAllText(_path)) ?? new ShortcutFile();
                _file.railroads ??= new List<RailroadShortcuts>();
            }
            catch (Exception ex)
            {
                ModEntry.Log?.Error("HotBar: couldn't read " + _path + ", starting with no shortcuts: " + ex.Message);
                _file = new ShortcutFile();
            }
        }

        // The save folder of the railroad being played; a multiplayer guest has none.
        private static string RailroadKey
        {
            get
            {
                string path = null;
                try
                {
                    path = StateManager.Shared?.SaveManager?.RailroadPath;
                }
                catch (Exception)
                {
                }
                return string.IsNullOrEmpty(path) ? "(multiplayer)" : Path.GetFileName(path.TrimEnd('/', '\\'));
            }
        }

        private static IKeyValueObject Game
        {
            get
            {
                try
                {
                    return StateManager.Shared?.Storage?.GameKeyValueObject;
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        // Single player, or hosting: the list lives in the save.
        private static bool InSave => Game != null && StateManager.CheckAuthorizedToChangeProperty(GameStorage.ObjectId, SaveKey);

        // A fresh copy each time: change it, then pass it to Save.
        public static List<Shortcut> Current => InSave ? SaveList() : FileList();

        private static List<Shortcut> SaveList()
        {
            Value saved = Game[SaveKey];
            var list = new List<Shortcut>();
            if (saved.Type != ValueType.Array)
                return list;
            foreach (Value v in saved.ArrayValue)
            {
                string id = v["carId"].StringValue;
                if (!string.IsNullOrEmpty(id))
                    list.Add(new Shortcut { carId = id, label = v["label"].StringValue ?? "" });
            }
            return list;
        }

        private static List<Shortcut> FileList()
        {
            string key = RailroadKey;
            RailroadShortcuts entry = _file.railroads.Find(r => r.railroad == key);
            return entry != null ? new List<Shortcut>(entry.shortcuts) : new List<Shortcut>();
        }

        public static Shortcut Find(string carId) => Current.Find(s => s.carId == carId);

        public static void Add(Car car, string label)
        {
            label = Clean(label);
            if (label.Length == 0)
                label = Clean(car.DisplayName);
            List<Shortcut> list = Current;
            Shortcut existing = list.Find(s => s.carId == car.id);
            if (existing != null)
                existing.label = label;
            else
                list.Add(new Shortcut { carId = car.id, label = label });
            Save(list);
        }

        public static void RemoveAt(int index)
        {
            List<Shortcut> list = Current;
            if (index < 0 || index >= list.Count)
                return;
            list.RemoveAt(index);
            Save(list);
        }

        public static void Move(int index, int by)
        {
            List<Shortcut> list = Current;
            int to = index + by;
            if (index < 0 || index >= list.Count || to < 0 || to >= list.Count)
                return;
            Shortcut s = list[index];
            list.RemoveAt(index);
            list.Insert(to, s);
            Save(list);
        }

        public static Car CarFor(Shortcut s)
        {
            TrainController trains = TrainController.Shared;
            return trains != null && trains.TryGetCarForId(s.carId, out Car car) ? car : null;
        }

        // Whether the camera can go to the car: a car sent off through an interchange keeps its
        // id but isn't on the map (the game's "bardo") until it comes back; a sold or scrapped
        // car is gone for good.
        public static Where Locate(Shortcut s, out Car car)
        {
            try
            {
                car = CarFor(s);
                if (car == null)
                    return Where.Gone;
                return car.IsInBardo ? Where.OffMap : Where.OnMap;
            }
            catch (Exception ex)
            {
                ModEntry.Log?.Error("HotBar: couldn't look up car " + s.carId + ": " + ex.Message);
                car = null;
                return Where.Gone;
            }
        }

        // What the list says about a car that can't be jumped to, or null when it can.
        public static string Absence(Where where) => where switch
        {
            Where.OffMap => "Off the railroad through an interchange. It comes back when it's returned.",
            Where.Gone => "That car isn't on this railroad any more.",
            _ => null,
        };

        public static void JumpTo(Shortcut s)
        {
            if (Locate(s, out Car car) != Where.OnMap)
                return;
            try
            {
                CameraSelector.shared?.FollowCar(car);
            }
            catch (Exception ex)
            {
                ModEntry.Log?.Error("HotBar: couldn't jump to " + car.DisplayName + ": " + ex.Message);
            }
        }

        public static string Clean(string label)
        {
            label = (label ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim();
            return label.Length > MaxLabel ? label.Substring(0, MaxLabel).TrimEnd() : label;
        }

        // Labels are the player's own text: don't let a "<" turn into rich-text markup.
        public static string Escape(string label) => (label ?? "").Replace("<", "<noparse><</noparse>");

        private static void Save(List<Shortcut> list)
        {
            try
            {
                if (InSave)
                {
                    Game[SaveKey] = Value.Array(list.Select(x => Value.Dictionary(new Dictionary<string, Value>
                    {
                        ["carId"] = Value.String(x.carId),
                        ["label"] = Value.String(x.label),
                    })).ToArray());
                }
                else
                {
                    string key = RailroadKey;
                    _file.railroads.RemoveAll(r => r.railroad == key);
                    _file.railroads.Add(new RailroadShortcuts { railroad = key, shortcuts = list });
                    if (_path != null)
                        File.WriteAllText(_path, JsonConvert.SerializeObject(_file, Formatting.Indented));
                }
            }
            catch (Exception ex)
            {
                ModEntry.Log?.Error("HotBar: couldn't save the shortcuts: " + ex.Message);
            }
            Changed?.Invoke();
        }
    }
}

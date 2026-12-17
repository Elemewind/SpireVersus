using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using SpireVersus.Combat;
using SpireVersus.Network;

namespace SpireVersus.Integration
{
    // Store stable mode keys and rule values only. Lobby and game objects never enter the file.
    internal sealed record SavedSettings(string Mode, VersusTransport Transport = VersusTransport.Steam,
        byte HpMultiplier = 1, DuelPreparation Preparation = DuelPreparation.None,
        byte StartingLives = 3, byte CheckpointMask = 7, bool NoPotions = false, byte ExtraEnergy = 0, byte TurnSeconds = 0,
        string CustomSeed = null, bool ReuseSeedOnRematch = false)
    {
        public RaceRules Race { get; init; }
        public ArenaRules Arena { get; init; }
        public byte ProgressiveDeckSize { get; init; } = ProgressiveRules.Default.StartingDeckSize;
        public ProgressiveReward ProgressiveReward { get; init; } = ProgressiveRules.Default.Reward;

        internal static SavedSettings Capture(VersusLobbyOptions options)
        {
            var host = options.ForHost();
            var rules = host.Rules;
            return new(host.Mode.Art.ToString(), host.Transport, host.HpMultiplier, host.Preparation,
                rules.StartingLives, rules.CheckpointMask, rules.NoPotions, rules.ExtraEnergy, rules.TurnSeconds,
                host.CustomSeed, host.ReuseSeedOnRematch)
            {
                Race = rules.Race, Arena = rules.Arena,
                ProgressiveDeckSize = rules.Progressive.StartingDeckSize,
                ProgressiveReward = rules.Progressive.Reward
            };
        }

        internal void Apply(VersusLobbyOptions options)
        {
            var mode = VersusMode.All.FirstOrDefault(m => m.Art.ToString() == Mode);
            var rules = new MatchRules(StartingLives, CheckpointMask, NoPotions, ExtraEnergy, TurnSeconds)
            {
                Race = this.Race, Arena = this.Arena,
                Progressive = new ProgressiveRules(ProgressiveDeckSize, ProgressiveReward)
            };
            if (mode == null || !Enum.IsDefined(Transport) || !Enum.IsDefined(Preparation) ||
                !VersusSeed.TryNormalize(CustomSeed, out string seed) ||
                (mode.Progressive && (seed != null || ReuseSeedOnRematch)) ||
                HpMultiplier is < 1 or > 4 || !rules.IsValid(mode.Checkpoints, mode.Progressive, starter: false) ||
                (!mode.Progressive && Preparation != DuelPreparation.None) || (!mode.HasDuel && HpMultiplier != 1))
                throw new InvalidDataException("This configuration contains unsupported rules.");
            options.Mode = mode;
            options.Transport = Transport;
            options.HpMultiplier = HpMultiplier;
            // Schema 1 stored the former per-player method chooser as zero.
            options.Preparation = mode.ResolvePreparation(Preparation);
            options.Rules = rules;
            options.CustomSeed = seed;
            options.ReuseSeedOnRematch = ReuseSeedOnRematch;
        }
    }

    internal sealed class MatchSettingsStore
    {
        private sealed class Document
        {
            public int Schema { get; set; }
            public Dictionary<string, SavedSettings> LastUsed { get; set; } = new();
            public Dictionary<string, SavedSettings> Presets { get; set; } = new();
        }

#if STS2_115
        private const string Key = "match-settings.json";
        private readonly Func<string> read;
        private readonly Action<string, bool> write;

        internal MatchSettingsStore(Func<string> read, Action<string, bool> write)
        {
            this.read = read;
            this.write = write;
        }

        internal static MatchSettingsStore ForMod()
        {
            var storage = new Lazy<MegaCrit.Sts2.Core.Modding.ModStorage>(() =>
                MegaCrit.Sts2.Core.Modding.ModStorage.For("SpireVersus")
                    ?? throw new IOException("Mod storage is unavailable."));
            return new MatchSettingsStore(
                () => !storage.Value.Exists(Key) ? null : storage.Value.ReadText(Key)
                    ?? throw new IOException("Cannot read Versus presets."),
                (json, damaged) =>
                {
                    var store = storage.Value;
                    if (damaged && !store.Copy(Key, "damaged-" + Guid.NewGuid().ToString("N") + ".json"))
                        throw new IOException("Cannot back up damaged Versus presets.");
                    if (!store.WriteText(Key, json) || store.ReadText(Key) != json)
                        throw new IOException("Could not verify saved Versus presets.");
                });
        }
#else
        private readonly string path;
        internal MatchSettingsStore(string path) => this.path = path;
#endif
        private static readonly JsonSerializerOptions format = new() { WriteIndented = true };

        private Document Read()
        {
#if STS2_115
            string json = read();
            if (json == null) return new Document { Schema = 1 };
#else
            string json;
            try { json = File.ReadAllText(path); }
            catch (FileNotFoundException) { return new Document { Schema = 1 }; }
            catch (DirectoryNotFoundException) { return new Document { Schema = 1 }; }
#endif
            var data = JsonSerializer.Deserialize<Document>(json) ?? throw new JsonException("Empty settings document.");
            if (data.Schema != 1) throw new InvalidDataException("Unsupported settings file version.");
            if (data.LastUsed == null || data.Presets == null) throw new JsonException("Invalid settings lists.");
            return data;
        }

        private void Change(Action<Document> update)
        {
#if STS2_114
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var writer = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
#endif
            Document data;
            bool damaged = false;
            try { data = Read(); }
            catch (JsonException) { data = new Document { Schema = 1 }; damaged = true; }
            update(data);
#if STS2_115
            write(JsonSerializer.Serialize(data, format), damaged);
#else
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(data, format));
            if (damaged) File.Replace(temporary, path, path + ".damaged-" + Guid.NewGuid().ToString("N"));
            else File.Move(temporary, path, true);
#endif
        }

        private static string Name(string raw)
        {
            string name = raw?.Trim();
            if (string.IsNullOrEmpty(name) || name.Length > 40 || name.Any(char.IsControl))
                throw new ArgumentException("Enter a preset name of 1–40 characters.");
            return name;
        }

        internal string[] Names() => Read().Presets.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToArray();

        internal void Restore(VersusLobbyOptions options, VersusMode mode)
        {
            var key = mode.Art.ToString();
            var defaults = new SavedSettings(key);
            defaults.Apply(options);
            if (Read().LastUsed.TryGetValue(key, out var saved))
            {
                if (saved?.Mode != key) throw new InvalidDataException("Invalid saved mode.");
                saved.Apply(options);
            }
        }

        internal void Remember(VersusLobbyOptions options)
        {
            var settings = SavedSettings.Capture(options);
            Change(data => data.LastUsed[settings.Mode] = settings);
        }

        internal void Save(string name, VersusLobbyOptions options)
        {
            name = Name(name);
            var settings = SavedSettings.Capture(options);
            Change(data => data.Presets[name] = settings);
        }

        internal void Load(string name, VersusLobbyOptions options)
        {
            if (!Read().Presets.TryGetValue(Name(name), out var saved) || saved == null)
                throw new InvalidDataException("Select an existing preset.");
            saved.Apply(options);
        }

        internal void Rename(string oldName, string newName)
        {
            oldName = Name(oldName);
            newName = Name(newName);
            Change(data =>
            {
                if (oldName == newName) return;
                if (data.Presets.ContainsKey(newName)) throw new ArgumentException("That preset name is already in use.");
                if (!data.Presets.Remove(oldName, out var saved)) throw new InvalidDataException("Select an existing preset.");
                data.Presets.Add(newName, saved);
            });
        }

        internal void Delete(string name) => Change(data =>
        {
            if (!data.Presets.Remove(Name(name))) throw new InvalidDataException("Select an existing preset.");
        });
    }
}

using System;
using System.Collections.Generic;
using System.IO;

namespace SpireVersus.Save
{
    // Keep each page in the mod's data root. Never interpret user text as a path.
    internal sealed class CheckpointStorage : ICheckpointStorage
    {
        private readonly Func<IEnumerable<string>> list;
        private readonly Func<string, byte[]> read;
        private readonly Func<string, byte[], bool> write;

        internal CheckpointStorage(Func<IEnumerable<string>> list, Func<string, byte[]> read,
            Func<string, byte[], bool> write)
        {
            this.list = list;
            this.read = read;
            this.write = write;
        }

#if STS2_115
        internal static CheckpointStorage ForMod()
        {
            var store = MegaCrit.Sts2.Core.Modding.ModStorage.For("SpireVersus")
                ?? throw new IOException("Mod storage is unavailable.");
            return new CheckpointStorage(() => store.List(),
                key => !store.Exists(key) ? null : store.ReadBytes(key)
                    ?? throw new IOException("Cannot read the Versus checkpoint."),
                store.WriteBytes);
        }
#endif

        private static string Key(Guid slot, int copy) => copy is 0 or 1 && slot != Guid.Empty
            ? $"match-{slot:N}-{copy}.bin" : throw new ArgumentException("Invalid checkpoint page.");

        public IEnumerable<Guid> Slots()
        {
            foreach (var key in list() ?? throw new IOException("Cannot list Versus checkpoints."))
                if (key is { Length: 44 } && Guid.TryParseExact(key.AsSpan(6, 32), "N", out var id)
                    && id != Guid.Empty && (key == Key(id, 0) || key == Key(id, 1)))
                    yield return id;
        }

        public byte[] Read(Guid slot, int copy) => read(Key(slot, copy));

        public void Write(Guid slot, int copy, byte[] contents)
        {
            if (!write(Key(slot, copy), contents))
                throw new IOException("Could not write the Versus checkpoint.");
        }
    }
}

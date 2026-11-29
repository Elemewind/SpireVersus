using System;

namespace SpireVersus.Network
{
    public enum RunStatus : byte { Exploring, AtCheckpoint, Finished, Defeated }

    // Only the owner advances this public view. Reconnect/retry uses a fresh session id.
    public sealed class PeerProgress
    {
        public uint Revision { get; private set; }
        public int Act { get; private set; }
        public int Floor { get; private set; }
        public RunStatus Status { get; private set; }

        public bool Apply(uint revision, int act, int floor, RunStatus status)
        {
            if (Revision == uint.MaxValue || revision != Revision + 1 ||
                (byte)status > (byte)RunStatus.Defeated || act < Act || floor < 0 ||
                (act == Act && floor < Floor) || Status == RunStatus.Finished ||
                Status == RunStatus.Defeated)
                return false;

            Revision = revision;
            Act = act;
            Floor = floor;
            Status = status;
            return true;
        }
    }
}

using System;
using System.Collections.Generic;

namespace DroneMaster.Flight
{
    /// <summary>World-space camera data. The receiving player renders the image locally.</summary>
    public readonly struct DroneViewPose
    {
        public readonly float X, Y, Z, Qx, Qy, Qz, Qw, Fov;
        public readonly bool Chase;

        public DroneViewPose(float x, float y, float z, float qx, float qy, float qz, float qw,
            float fov, bool chase)
        {
            X = x; Y = y; Z = z;
            Qx = qx; Qy = qy; Qz = qz; Qw = qw;
            Fov = fov; Chase = chase;
        }

        internal bool Valid
        {
            get
            {
                float norm = Qx * Qx + Qy * Qy + Qz * Qz + Qw * Qw;
                return norm > .99f && norm < 1.01f && Fov > 0f && Fov < 180f &&
                       Finite(X) && Finite(Y) && Finite(Z);
            }
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    /// <summary>
    /// Per-connection commands and results. Bind to a trusted session once at admission.
    /// Remote input handlers must call TryAcceptInput before applying a command, and
    /// cancel any buffered commands on ControlEnded. Sequences start at one per lease.
    /// </summary>
    public interface IDroneControlSession
    {
        int PlayerId { get; }
        long JoinOrder { get; }
        string Nickname { get; }
        bool Connected { get; }
        int Controlled { get; }
        int Watching { get; }
        int PendingId { get; }
        ulong Lease { get; }
        bool Request(int id, bool watchIfBusy = false);
        bool CanControl(int id, ulong lease);
        bool TryAcceptInput(int id, ulong lease, ulong sequence);
        bool PublishView(int id, ulong lease, DroneViewPose pose);
        bool TryGetView(out DroneViewPose pose);
        void Release();
    }

    public sealed class DroneSession : IDroneControlSession
    {
        public DroneAuthority Room { get; }
        public int PlayerId { get; }
        public long JoinOrder { get; }
        public string Nickname { get; }
        public bool Connected { get; internal set; } = true;
        public int Controlled { get; internal set; }
        public int Watching { get; internal set; }
        public int PendingId { get; internal set; }
        public ulong Lease { get; internal set; }
        internal bool WatchOnly;
        internal bool Won;
        internal ulong LastInput;

        internal DroneSession(DroneAuthority room, int playerId, long joinOrder, string nickname)
        {
            Room = room;
            PlayerId = playerId;
            JoinOrder = joinOrder;
            Nickname = nickname ?? string.Empty;
        }

        // The boolean result means queued. Read Controlled / Watching after ResolveTick.
        public bool Request(int id, bool watchIfBusy = false) => Room.Queue(this, id, watchIfBusy);

        public bool AcquireLocal(int id, bool watchIfBusy = false)
        {
            if (Room.PlayerCount != 1 || !Request(id, watchIfBusy)) return false;
            Room.ResolveTick();
            return Controlled == id;
        }

        // Reserved for the authoritative inventory transaction that creates a brand-new drone.
        public bool RegisterAndAcquireNew(int id) => Room.Deploy(this, id);

        public bool CanControl(int id, ulong lease) =>
            Connected && lease != 0 && lease == Lease && Controlled == id && Room.Owner(id) == this;

        public bool TryAcceptInput(int id, ulong lease, ulong sequence)
        {
            if (sequence <= LastInput || !CanControl(id, lease)) return false;
            LastInput = sequence;
            return true;
        }

        public bool PublishView(int id, ulong lease, DroneViewPose pose) =>
            CanControl(id, lease) && pose.Valid && Room.SetView(id, pose);

        public bool TryGetView(out DroneViewPose pose) => Room.TryReadView(Watching, out pose);
        public void Release() => Room.Release(this);
        public void Disconnect() => Room.Disconnect(this);
    }

    /// <summary>
    /// One authority per room. Run on the simulation thread. The host and guests all
    /// queue through their own sessions. Only the server advances Tick, once after
    /// collecting requests for that simulation step. Drone IDs are assigned at deployment.
    /// </summary>
    public sealed class DroneAuthority
    {
        private const int Capacity = 4;

        private sealed class Aircraft
        {
            internal DroneSession Owner;
            internal DroneViewPose Pose;
        }

        // Members remain in admission order. Removing a connection never renumbers the rest.
        private readonly List<DroneSession> members = new(Capacity);
        private readonly Dictionary<int, Aircraft> fleet = new();
        private readonly HashSet<int> claimed = new();
        private readonly (int id, int playerId, bool switched)[] ended = new (int, int, bool)[Capacity];
        private int nextPlayer;
        private long nextOrder;
        private ulong nextLease;

        public int PlayerCount => members.Count;
        public long Tick { get; private set; } = 1;

        /// <summary>Drone ID, previous player ID, and whether the same pilot switched to another drone.</summary>
        public event Action<int, int, bool> ControlEnded;

        public DroneSession Join(string nickname)
        {
            if (members.Count >= Capacity) return null;
            var session = new DroneSession(this, ++nextPlayer, ++nextOrder, nickname);
            members.Add(session);
            return session;
        }

        public bool IsRegistered(int id) => fleet.ContainsKey(id);
        public DroneSession Owner(int id) => fleet.TryGetValue(id, out var drone) ? drone.Owner : null;

        public bool RegisterDrone(int id)
        {
            if (id <= 0 || fleet.ContainsKey(id)) return false;
            fleet.Add(id, new Aircraft());
            return true;
        }

        public bool RemoveDrone(int id)
        {
            if (!fleet.TryGetValue(id, out var drone)) return false;
            fleet.Remove(id);
            foreach (var session in members)
            {
                if (session.PendingId == id) session.PendingId = 0;
                if (session.Watching == id)
                {
                    session.Watching = 0;
                    session.PendingId = 0;
                }
            }
            if (drone.Owner != null) Release(drone.Owner);
            return true;
        }

        internal bool Deploy(DroneSession player, int id)
        {
            if (!player.Connected || player.Controlled != 0 || player.Watching != 0 ||
                player.PendingId != 0 || !RegisterDrone(id)) return false;
            Grant(player, id);
            return true;
        }

        internal bool Queue(DroneSession player, int id, bool watchIfBusy)
        {
            if (!player.Connected || player.PendingId != 0 || !fleet.TryGetValue(id, out var drone))
                return false;
            bool busy = drone.Owner != null && drone.Owner != player;
            if (busy && player.Controlled != 0 && !watchIfBusy) return false;

            // A spectator request cannot accidentally claim a drone vacated before resolution.
            player.WatchOnly = busy;
            player.PendingId = id;
            return true;
        }

        public void ResolveTick()
        {
            // Judge every request against the same ownership snapshot. A successful
            // transfer cannot open up a second claim on its old aircraft in this tick.
            claimed.Clear();
            foreach (var player in members)
            {
                int id = player.PendingId;
                player.Won = id != 0 && !player.WatchOnly &&
                             (player.Controlled == id || (Owner(id) == null && claimed.Add(id)));
            }

            int count = 0;
            foreach (var player in members)
            {
                int id = player.PendingId;
                if (id == 0) continue;
                player.PendingId = 0;
                if (player.Controlled == id) continue;
                // Losing a switch never surrenders the old drone. Only an explicit
                // confirmation on an occupied drone can switch a pilot into spectating.
                if (player.Controlled != 0 && !player.Won && !player.WatchOnly) continue;
                if (player.Controlled != 0)
                {
                    ended[count++] = (player.Controlled, player.PlayerId, player.Won);
                    Revoke(player);
                }
                if (player.Won) Grant(player, id);
                else player.Watching = id;
            }
            Tick++;
            for (int i = 0; i < count; i++)
            {
                var entry = ended[i];
                ControlEnded?.Invoke(entry.id, entry.playerId, entry.switched);
            }
        }

        private void Grant(DroneSession player, int id)
        {
            var drone = fleet[id];
            drone.Owner = player;
            drone.Pose = default;
            player.Lease = ++nextLease;
            player.Controlled = id;
            player.Watching = 0;
            player.LastInput = 0;
        }

        private void Revoke(DroneSession player)
        {
            // Keep the last frame available to viewers while an aircraft is unoccupied.
            if (fleet.TryGetValue(player.Controlled, out var drone)) drone.Owner = null;
            player.Controlled = 0;
            player.Lease = 0;
            player.LastInput = 0;
        }

        internal void Release(DroneSession player)
        {
            player.PendingId = 0;
            player.Watching = 0;
            int old = player.Controlled;
            if (old == 0) return;
            Revoke(player);
            ControlEnded?.Invoke(old, player.PlayerId, false);
        }

        internal void Disconnect(DroneSession player)
        {
            if (!members.Remove(player)) return;
            player.Connected = false;
            Release(player);
        }

        internal bool SetView(int id, DroneViewPose pose)
        {
            fleet[id].Pose = pose;
            return true;
        }

        internal bool TryReadView(int id, out DroneViewPose pose)
        {
            pose = fleet.TryGetValue(id, out var drone) ? drone.Pose : default;
            return pose.Valid;
        }
    }
}

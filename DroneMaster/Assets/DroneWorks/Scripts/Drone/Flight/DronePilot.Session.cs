using System;
using System.Collections.Generic;
using DroneMaster.Station;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace DroneMaster.Flight
{
    public sealed partial class DronePilot
    {
        public DroneAuthority Authority => Session?.Room;
        public DroneSession Session { get; private set; }
        public int CurrentId { get; private set; }
        public bool InFlight => CurrentId != 0;
        public bool IsSpectating { get; private set; }
        public event Action FlightChanged;
        internal Func<int, DroneStationSource> FavoriteSource { get; set; }
        internal TMP_FontAsset TabletFont { get; set; }

        private readonly Dictionary<int, DroneStationSource> sources = new();
        private readonly List<int> missing = new();
        private bool hostsRoom;
        private int sourceRevision = -1;
        private float nextSourceCheck;
        private ulong lease;
        private int confirmTarget;
        private DroneSession confirmOwner;

        private void CreateLocalSession()
        {
            var room = new DroneAuthority();
            AssignSession(room, room.Join("나"));
            hostsRoom = true;
        }

        // A bound external room owns the fleet registry and advances its own simulation tick.
        public void AssignSession(DroneAuthority authority, DroneSession session)
        {
            if (!ui || !ui.IsFieldTablet || session == null || session.Room != authority || !session.Connected)
                throw new ArgumentException("A connected session in the supplied tablet room is required.");
            if (Session == session) return;
            StopFlying();
            DetachSession();
            Session = session;
            Authority.ControlEnded += OnControlEnded;
            sources.Clear();
            current = previous = null;
            sourceRevision = -1;
        }

        private void DetachSession()
        {
            if (Session == null) return;
            Authority.ControlEnded -= OnControlEnded;
            if (hostsRoom) Session.Disconnect();
            Session = null;
            hostsRoom = false;
        }

        private void TrackSource(DroneStationSource source)
        {
            sources[source.Number] = source;
            if (hostsRoom && !Authority.IsRegistered(source.Number)) Authority.RegisterDrone(source.Number);
        }

        private void CheckSources()
        {
            // Source add/remove is revisioned. Poll for independent motor changes at 5 Hz.
            // SyncSession still checks the active aircraft on every input and view update.
            if (sourceRevision == DroneStationSource.Revision && Time.unscaledTime < nextSourceCheck) return;
            sourceRevision = DroneStationSource.Revision;
            nextSourceCheck = Time.unscaledTime + .2f;
            // A source can disappear while its pilot is disconnected or while the tablet is closed.
            foreach (var pair in sources)
                if (!Available(pair.Value) || pair.Value.Number != pair.Key)
                    missing.Add(pair.Key);
            foreach (int id in missing)
            {
                sources.Remove(id);
                if (hostsRoom) Authority.RemoveDrone(id);
            }
            if (missing.Count != 0) fleet.RemoveAll(source => !source);
            missing.Clear();
            foreach (var source in DroneStationSource.Active)
                if (Available(source) && source.gameObject.scene == gameObject.scene && !sources.ContainsKey(source.Number))
                    TrackSource(source);
        }

        private void FixedUpdate()
        {
            if (!hostsRoom || Authority.PlayerCount == 1 && Session.PendingId == 0) return;
            CheckSources();
            Authority.ResolveTick();
        }

        public bool RequestFlight(int id)
        {
            if (!isActiveAndEnabled || !ui || !ui.IsDroneActive || Session == null || !Session.Connected ||
                flight == null || id <= 0 || confirmTarget != 0 || transitionFrame == Time.frameCount ||
                Session.PendingId != 0) return false;
            CheckSources();
            if (!sources.TryGetValue(id, out var source) || !Available(source)) return false;
            if (Session.Controlled == id)
            {
                if (picker.IsOpen) RestoreFlightCursor();
                return true;
            }
            if (ActiveDrone && Authority.Owner(id) is DroneSession owner)
            {
                // Switching to a spectator seat would give up control. Require explicit consent.
                confirmTarget = id;
                confirmOwner = owner;
                ApplyNeutralInput();
                picker.Hide();
                fire.Disable();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                view.ConfirmWatch(CurrentId, id);
                return true;
            }
            if (!hostsRoom || Authority.PlayerCount > 1) return Session.Request(id);
            if (!Session.AcquireLocal(id)) return false;
            SyncSession();
            return true;
        }

        private void ApplyNeutralInput()
        {
            if (ActiveDrone && Session.CanControl(CurrentId, lease))
                ActiveDrone.SetInput(Vector2.zero, 0f, 0f, false);
        }

        private void RequestVacantDrone()
        {
            if (IsSpectating && Authority.Owner(CurrentId) == null) RequestFlight(CurrentId);
        }

        private void ConfirmWatch()
        {
            if (confirmTarget != 0 && Authority.Owner(confirmTarget) == confirmOwner &&
                Session.CanControl(CurrentId, lease))
                Session.Request(confirmTarget, watchIfBusy: true);
            CancelWatch();
        }

        private void CancelWatch()
        {
            confirmTarget = 0;
            confirmOwner = null;
            view.DismissConfirmation();
            transitionFrame = Time.frameCount;
            if (ActiveDrone) RestoreFlightCursor();
        }

        public void LeaveFlight()
        {
            if (confirmTarget != 0) CancelWatch();
            else StopFlying();
        }

        internal bool HandleFieldShortcuts() =>
            !InFlight && favoriteMap != null && favoriteMap.enabled && Session.PendingId == 0 &&
            transitionFrame != Time.frameCount && CheckFavoriteKeys();

        private void OnControlEnded(int id, int playerId, bool switched)
        {
            // Runs synchronously on revocation, before the next physics step or any new grant's input.
            if (playerId != Session.PlayerId || id != CurrentId || !ActiveDrone) return;
            if (switched) ActiveDrone.ReleaseForSwitch();
            else ActiveDrone.EndControl();
            ActiveDrone = null;
        }

        private void SyncSession()
        {
            // A remote spawn/despawn may have been delivered between Update and LateUpdate.
            if (sourceRevision != DroneStationSource.Revision) CheckSources();
            int id = Session.Controlled != 0 ? Session.Controlled : Session.Watching;
            if (id == 0)
            {
                if (InFlight) StopFlying();
                return;
            }
            if (!ui || !ui.IsDroneActive || !sources.TryGetValue(id, out var source) || !Available(source) ||
                (Session.Controlled != 0 && !Session.CanControl(id, Session.Lease)))
            {
                StopFlying();
                return;
            }
            if (Session.Controlled != 0)
            {
                if (!ActiveDrone || CurrentId != id || lease != Session.Lease) Activate(source);
                else if (confirmTarget != 0 && Authority.Owner(confirmTarget) != confirmOwner) CancelWatch();
            }
            else if (!IsSpectating || CurrentId != id)
            {
                if (!InFlight) SaveCursor();
                flight.Disable();
                picker.Hide();
                ActiveDrone = null;
                aligningLens = null;
                CurrentId = id;
                IsSpectating = true;
                lease = 0;
                confirmTarget = 0;
                confirmOwner = null;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                view.Watch(source);
                NotifyFlightChange();
            }
        }

        private void NotifyFlightChange()
        {
            transitionFrame = Time.frameCount;
            FlightChanged?.Invoke();
        }

        // Capture the actual lens after DroneChaseStabilizer has resolved wall contacts.
        private void PublishCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!ActiveDrone || camera != view.Camera || !Session.CanControl(CurrentId, lease)) return;
            camera.transform.GetPositionAndRotation(out var p, out var q);
            Session.PublishView(CurrentId, lease,
                new DroneViewPose(p.x, p.y, p.z, q.x, q.y, q.z, q.w, camera.fieldOfView, chase));
        }
    }
}

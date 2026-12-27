using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DroneMaster.Station
{
    /// <summary>Shares drone outputs when available, otherwise renders only the visible viewpoints.</summary>
    internal sealed class DroneStationFeeds : IDisposable
    {
        internal sealed class Entry
        {
            public int Number { get; }
            public DroneStationSource Source { get; }
            public int RosterIndex { get; set; }
            public Vector3 Position => Source ? Source.transform.position : demoPose.position;
            private readonly Pose demoPose;

            internal Entry(DroneStationSource source)
            {
                Source = source;
                Number = source.Number;
            }

            internal Entry(int number, Vector3 position, Vector3 target)
            {
                Number = number;
                demoPose = new Pose(position, Quaternion.LookRotation(target - position));
            }

            internal void Aim(Camera camera)
            {
                if (Source)
                {
                    Transform view = Source.View;
                    camera.transform.SetPositionAndRotation(view.position, view.rotation);
                    camera.fieldOfView = Source.FeedCamera ? Source.FeedCamera.fieldOfView : 60f;
                }
                else
                {
                    camera.transform.SetPositionAndRotation(demoPose.position, demoPose.rotation);
                    camera.fieldOfView = 42f;
                }
            }
        }

        private readonly Transform parent;
        private readonly bool allowDemo;
        private readonly List<Entry> entries = new();
        private readonly Dictionary<int, Entry> byNumber = new();
        private readonly HashSet<int> seen = new();
        private readonly List<Slot> pool = new();
        private int revision = -1;
        private int used;
        private int frame;

        public IReadOnlyList<Entry> Entries => entries;
        public bool IsDemo { get; private set; }

        public DroneStationFeeds(Transform parent)
        {
            this.parent = parent;
            allowDemo = !DroneFieldTablet.IsTestMap(parent.gameObject.scene);
        }

        // Rift's translucent gas also writes alpha. A camera image must not reveal UI behind it.
        internal static RenderTextureFormat FeedFormat(Transform parent) =>
            DroneFieldTablet.IsTestMap(parent.gameObject.scene) &&
            SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float)
                ? RenderTextureFormat.RGB111110Float : RenderTextureFormat.ARGB32;

        public Entry Find(int number) => byNumber.TryGetValue(number, out var entry) ? entry : null;

        public bool Refresh()
        {
            if (revision == DroneStationSource.Revision) return false;
            revision = DroneStationSource.Revision;
            if (IsDemo && !DroneStationSource.HasRegistered) return false;
            entries.Clear();
            // Once real drones have registered, an empty roster means none are available.
            IsDemo = allowDemo && !DroneStationSource.HasRegistered;
            if (IsDemo)
            {
                AddDemoViews();
            }
            else
            {
                // Slot.Bind uses identity to decide which views need an immediate render.
                seen.Clear();
                foreach (DroneStationSource source in DroneStationSource.Active)
                {
                    if (!seen.Add(source.Number))
                    {
                        Debug.LogWarning($"Duplicate drone number {source.Number} ignored.", source);
                        continue;
                    }
                    Entry previous = Find(source.Number);
                    entries.Add(previous != null && previous.Source == source ? previous : new Entry(source));
                }
                entries.Sort((a, b) => a.Number.CompareTo(b.Number));
            }
            byNumber.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                entries[i].RosterIndex = i;
                byNumber.Add(entries[i].Number, entries[i]);
            }
            return true;
        }

        private void AddDemoViews()
        {
            // DroneWorks has a 100 m test terrain with four numbered sectors and a central pass.
            // These are viewpoints only, never world objects or radar targets.
            void Add(Vector3 position, Vector3 target) => entries.Add(new Entry(entries.Count + 1, position, target));
            Add(new(7, 16, 85), new(37, 9, 60));
            Add(new(95, 29, 89), new(60, 13, 67));
            Add(new(43, 5, 69), new(53, 6, 25));
            Add(new(21, 35, 47), new(56, 13, 30));
            Add(new(34, 28, 98), new(50, 13, 72));
            Add(new(60, 22, 47), new(73, 12, 25));
            Add(new(25, 43, 5), new(30, 8, 30));
            Add(new(84, 12, 92), new(64, 8, 65));
            Add(new(45, 38, 56), new(40, 14, 39));
            Add(new(8, 10, 12), new(35, 6, 39));
            Add(new(40, 12, 40), new(28, 14, 18));
            Add(new(60, 9, 73), new(85, 11, 77));
            Add(new(71, 47, 10), new(71, 3, 23));
            Add(new(12, 18, 42), new(43, 11, 51));
            Add(new(57, 39, 89), new(33, 7, 68));
            Add(new(50, 99, 43), new(50, 0, 50));
        }

        public void BeginFrame() => used = 0;

        public RenderTexture ShowPreview(Entry entry, float aspect, int width, bool priority)
        {
            if (used == pool.Count) pool.Add(new Slot(parent, used));
            return pool[used++].Bind(entry, aspect, width, priority);
        }

        public void EndFrame()
        {
            // Refresh new and focused views immediately. Spread other tiles over up to four frames at 4×4.
            int period = Mathf.Max(1, (used + 3) / 4);
            for (int i = 0; i < used; i++) pool[i].Render(i % period == frame % period);
            for (int i = used; i < pool.Count; i++) pool[i].Release();
            frame++;
        }

        public void Hide()
        {
            foreach (Slot slot in pool) slot.Release();
            used = 0;
        }

        public void Dispose()
        {
            foreach (Slot slot in pool) slot.Dispose();
            pool.Clear();
        }

        private sealed class Slot : IDisposable
        {
            private readonly Camera camera;
            private RenderTexture texture;
            private Entry entry;
            private bool immediate;

            public Slot(Transform parent, int index)
            {
                var go = new GameObject($"Station preview {index + 1}");
                go.transform.SetParent(parent, false);
                camera = go.AddComponent<Camera>();
                camera.enabled = false;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.nearClipPlane = 0.1f;
                camera.cullingMask &= ~(1 << 5); // UI layer
            }

            public RenderTexture Bind(Entry next, float aspect, int width, bool priority)
            {
                width = Mathf.Clamp(width, 32, 2048);
                int height = Mathf.Clamp(Mathf.RoundToInt(width / Mathf.Max(aspect, 0.1f)), 32, 2048);
                immediate = priority || entry != next;
                entry = next;
                if (!texture)
                {
                    texture = new RenderTexture(width, height, 24, FeedFormat(camera.transform))
                    {
                        name = camera.name,
                        wrapMode = TextureWrapMode.Clamp
                    };
                }
                if (texture.width != width || texture.height != height)
                {
                    camera.targetTexture = null;
                    texture.Release();
                    texture.width = width;
                    texture.height = height;
                }
                if (!texture.IsCreated())
                {
                    texture.Create();
                    camera.targetTexture = texture;
                    camera.aspect = (float)width / height;
                    immediate = true;
                }
                return texture;
            }

            public void Render(bool scheduled)
            {
                camera.enabled = scheduled || immediate;
                if (camera.enabled) entry.Aim(camera);
            }

            public void Release()
            {
                if (entry == null) return;
                entry = null;
                if (camera)
                {
                    camera.enabled = false;
                    camera.targetTexture = null;
                }
                if (texture) texture.Release();
            }

            public void Dispose()
            {
                Release();
                if (texture) Object.Destroy(texture);
                if (camera) Object.Destroy(camera.gameObject);
            }
        }
    }
}

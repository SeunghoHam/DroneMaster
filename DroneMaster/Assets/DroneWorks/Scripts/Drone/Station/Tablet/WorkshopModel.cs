using System;
using System.Collections.Generic;
using UnityEngine;

namespace DroneMaster.Station
{
    // All geometry, grade variants and the inspection camera live in WorkshopDrone.prefab.
    public sealed class WorkshopModel : MonoBehaviour
    {
        [Serializable]
        private sealed class Variant
        {
            public GameObject root = null;
            public Transform focusPoint = null;
        }

        [Serializable]
        private sealed class Part
        {
            public Variant C = null, B = null, A = null, S = null;
            public Variant Grade(int i) => i switch { 0 => C, 1 => B, 2 => A, _ => S };
        }

        [SerializeField] private Camera lens;
        [SerializeField] private Part frame, engine, battery, cameraModule, payload;
        private readonly Variant[] active = new Variant[5];
        private readonly List<Renderer>[] visible = new List<Renderer>[5];
        private MaterialPropertyBlock block;
        internal RenderTexture Texture => lens.targetTexture;
        private float yaw, pitch, zoom, size;
        private Quaternion rotation = Quaternion.identity;
        private Vector3 center;
        private int focus = -1, highlight = -2;
        private bool blueprint;
        private float transition;

        internal void Show(bool on)
        {
            if (!lens) return;
            lens.enabled = on;
            if (!on && Texture) Texture.Release();
        }

        internal void Set(int part, int grade)
        {
            var group = part switch { 0 => frame, 1 => engine, 2 => battery, 3 => cameraModule, _ => payload };
            var next = group.Grade(grade);
            if (next == active[part] && next.root.activeSelf) return;
            for (int i=0; i<4; i++)
                group.Grade(i).root.SetActive(i == grade);
            active[part] = next;
            var renderers = visible[part] ??= new List<Renderer>();
            next.root.GetComponentsInChildren(false, renderers);
            highlight = -2;
        }

        private Vector3 Anchor(int part)
        {
            var variant = active[part];
            return variant.focusPoint ? variant.focusPoint.position : variant.root.transform.position;
        }

        internal void View(int index, bool plan, bool snap = false)
        {
            blueprint = plan;
            focus = index;
            yaw = plan ? 0 : index switch { 1 => 25, 2 => -32, 3 => -12, 4 => -38, _ => -27 };
            pitch = plan ? 90 : index switch { 2 => 51, 3 => 4, 4 => -22, _ => 24 };
            zoom = 1;
            transition = snap ? 1 : 0;
            highlight = -2;
            if (snap) Tick();
        }

        internal void Orbit(Vector2 delta, float scroll)
        {
            if (blueprint) return;
            yaw -= delta.x*.32f;
            pitch = Mathf.Clamp(pitch+delta.y*.22f,-58,74);
            zoom = Mathf.Clamp(zoom-scroll*.08f,focus<0 ? .96f : .8f,1.28f);
        }

        internal void Tick()
        {
            transition = Mathf.Min(1,transition+Time.unscaledDeltaTime/.48f);
            float t = transition >= 1 ? 1 : 1-Mathf.Exp(-12*Time.unscaledDeltaTime);
            float goal = focus < 0 ? (blueprint ? 1.88f : 1.96f)
                : focus switch { 0 => 1.24f, 1 => .86f, 2 => .73f, _ => .62f };
            size = Mathf.Lerp(size,goal*zoom,t);
            rotation = Quaternion.Slerp(rotation, Quaternion.Euler(pitch,yaw,0),t);
            var aim = focus < 0 ? Vector3.zero : transform.InverseTransformPoint(Anchor(focus)) + rotation * new Vector3(.41f,-.16f,0)*size;
            center = Vector3.Lerp(center,aim,t);
            // Screen-space canvas scaling affects world transforms but not camera clip distances.
            float scale = Mathf.Max(.001f, Mathf.Abs(transform.lossyScale.x));
            lens.orthographicSize = size * scale;
            lens.nearClipPlane = .1f * scale;
            lens.farClipPlane = 15 * scale;
            lens.transform.SetLocalPositionAndRotation(center - rotation*Vector3.forward*6,rotation);
        }

        internal Vector2 Pin(int i)
        {
            var pos = lens.WorldToViewportPoint(Anchor(i));
            return new Vector2(pos.x,pos.y);
        }

        internal int Pick(Vector2 uv)
        {
            Ray ray = lens.ViewportPointToRay(uv);
            float best = float.PositiveInfinity;
            int hit = -1;
            for (int i=0;i<5;i++)
            {
                if (Vector2.Distance(uv,Pin(i)) < .025f) return i;
                foreach (var r in visible[i])
                    if (r.bounds.IntersectRay(ray,out float d) && d < best)
                    {
                        best = d;
                        hit = i;
                    }
            }
            return hit;
        }

        internal void Highlight(int index)
        {
            if (highlight == index) return;
            highlight = index;
            block ??= new MaterialPropertyBlock();
            for (int i=0;i<5;i++)
            {
                block.SetFloat("_Focus",i == index ? 1 : focus >= 0 ? -1 : 0);
                block.SetFloat("_Plan",blueprint ? 1 : 0);
                foreach (var r in visible[i]) r.SetPropertyBlock(block);
            }
        }

    }
}

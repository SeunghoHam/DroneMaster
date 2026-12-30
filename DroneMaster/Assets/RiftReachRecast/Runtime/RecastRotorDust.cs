using DroneMaster.Flight;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiftReachRecast
{
    public sealed partial class RecastAtmosphere
    {
        // Only the locally piloted motor can use the pool. "Parked" craft sleep
        // and there is no physics sampling or per-drone particle system for them.
        const int ParticleBudget = 48;
        ParticleSystem dust;
        ParticleSystemRenderer dustRenderer;
        Material dustMaterial;
        DroneMotor motor;
        Rigidbody body;
        float fraction;
        int sequence;
        public int LiveDustCount => dust ? dust.particleCount : 0;

        void PrepareDust()
        {
            var go = new GameObject("Rotor sediment pool") {layer=1};
            go.transform.SetParent(transform,false);
            dust = go.AddComponent<ParticleSystem>();
            dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = ParticleBudget;
            main.gravityModifier = .16f;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = dust.emission;
            emission.enabled = false;
            var shape = dust.shape;
            shape.enabled = false;
            var size = dust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f,AnimationCurve.EaseInOut(0,.23f,1,1f));
            var opacity = dust.colorOverLifetime;
            opacity.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.16f),new GradientAlphaKey(0,1)});
            opacity.color = new ParticleSystem.MinMaxGradient(gradient);
            dustRenderer = dust.GetComponent<ParticleSystemRenderer>();
            dustMaterial = new Material(localShader) {name="Recast rotor sediment"};
            dustMaterial.EnableKeyword("RR_DUST");
            dustMaterial.SetTexture("_Plume",plume);
            dustMaterial.SetInt("_Cull",(int)CullMode.Off);
            dustMaterial.SetInt("_ZTest",(int)CompareFunction.LessEqual);
            dustRenderer.sharedMaterial = dustMaterial;
            dustRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            dustRenderer.shadowCastingMode = ShadowCastingMode.Off;
            dustRenderer.receiveShadows = false;
            dustRenderer.lightProbeUsage = LightProbeUsage.Off;
            dustRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            dustRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        void ClearDust()
        {
            fraction = 0;
            if (dust && dust.isPlaying) dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void FixedUpdate()
        {
            DroneMotor active = pilot ? pilot.ActiveDrone : null;
            if (active != motor)
            {
                ClearDust();
                motor = active;
                body = motor ? motor.GetComponent<Rigidbody>() : null;
            }
            if (!rotorDust || !localShader || !plume || !primary || !motor || !motor.IsControlled ||
                !motor.isActiveAndEnabled || !body || body.isKinematic || body.IsSleeping() ||
                (body.position-primary.transform.position).sqrMagnitude > 45f*45f || body.linearVelocity.y>.035f)
            {
                ClearDust();
                return;
            }

            // This script runs after the motor's FixedUpdate. Include weight compensation
            // in the observed rotor load; never issue additional forces or simulation steps.
            Vector3 thrust = body.GetAccumulatedForce(Time.fixedDeltaTime) / body.mass;
            if (!body.useGravity) thrust -= Physics.gravity;
            if (thrust.y <= .1f ||
                !Physics.Raycast(body.position,Vector3.down,out RaycastHit hit,2.9f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                hit.distance < .22f || hit.normal.y < .8f || !hit.transform.IsChildOf(transform) ||
                hit.collider is not MeshCollider ground || !ground.sharedMesh ||
                !ground.sharedMesh.name.StartsWith("Collision_Basin_",System.StringComparison.Ordinal))
            {
                ClearDust();
                return;
            }

            var p = transform.InverseTransformPoint(hit.point);
            int index = GridIndex(p);
            // Neither water mesh carries a collider. The submerged basin under it must not emit.
            if (p.y <= -.24f || index<0 || sediment==null || index>=sediment.Length || sediment[index]<130)
            {
                ClearDust();
                return;
            }

            if (!dust) PrepareDust();
            dust.transform.position = hit.point;
            if (!dust.isPlaying) dust.Play();
            float strength = Mathf.Clamp01(thrust.magnitude/12f) * (1-hit.distance/2.9f) * sediment[index]/255f;
            fraction += Time.fixedDeltaTime * Mathf.Min(65f,100f*strength);
            while (fraction >= 1f)
            {
                --fraction;
                float phi = (sequence++ % 377)*2.399963f;
                float variation = (sequence*37 % 101)*.01f;
                Vector3 dir = Vector3.ProjectOnPlane(new Vector3(Mathf.Sin(phi),0,Mathf.Cos(phi)), hit.normal).normalized;
                var e = new ParticleSystem.EmitParams
                {
                    position = hit.point + hit.normal*.11f + dir*(.23f+.36f*variation),
                    velocity = dir*(.8f+strength*2f+variation) + hit.normal*(.47f+.45f*variation),
                    rotation = phi * Mathf.Rad2Deg,
                    startLifetime = .43f + .29f*variation,
                    startSize = 1.15f + variation,
                    startColor = new Color(.71f,.59f,.45f,.19f+.19f*strength)
                };
                dust.Emit(e,1);
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmoReg
{
    /// <summary>
    /// Gentle helical rising wind column for Sylva Glide exploration (e.g., Dawn Valley ridge & Firefly Gorge).
    /// Calls ThirdPersonMotor.ApplyUpdraftLift(...) smoothly while the player glides or jumps inside.
    /// Optionally generates lightweight soft wind-ring particles if none are attached by the scene builder.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class UpdraftZone : MonoBehaviour
    {
        [Header("Updraft Lift Tuning")]
        public float liftAcceleration = 14.5f;
        public float maxUpdraftHeight = 18f;
        public float zoneRadius = 3.6f;
        public float zoneHeight = 16f;
        public bool requireGlideOrAirborne = true;

        [Header("Visual Wind Rings")]
        public bool autoBuildWindParticles = true;
        public Color windTint = new Color(0.76f, 0.98f, 0.96f, 0.55f);

        private Collider triggerCollider;
        private readonly HashSet<ThirdPersonMotor> activeMotorsInTrigger = new HashSet<ThirdPersonMotor>();
        private ThirdPersonMotor cachedFallbackMotor;
        private float fallbackScanTimer;

        private ParticleSystem proceduralParticles;
        private Material ownedParticleMaterial;
        private Texture2D ownedParticleTexture;

        private void Awake()
        {
            ConfigureTriggerCollider();
            if (autoBuildWindParticles && GetComponentInChildren<ParticleSystem>(true) == null)
            {
                BuildSoftWindRingParticles();
            }
        }

        private void OnDisable()
        {
            activeMotorsInTrigger.Clear();
        }

        private void ConfigureTriggerCollider()
        {
            triggerCollider = GetComponent<Collider>();
            if (triggerCollider != null)
            {
                triggerCollider.isTrigger = true;
                if (triggerCollider is CapsuleCollider cap)
                {
                    if (cap.radius < 0.6f && cap.height <= 2.1f)
                    {
                        cap.radius = zoneRadius;
                        cap.height = zoneHeight;
                        cap.center = new Vector3(0f, zoneHeight * 0.5f, 0f);
                    }
                    else
                    {
                        zoneRadius = cap.radius;
                        zoneHeight = cap.height;
                    }
                }
            }

            // Use Ignore Raycast / CameraIgnore layer if not already on a specialized trigger layer
            int waterTriggerLayer = LayerMask.NameToLayer("WaterTrigger");
            if (gameObject.layer == 0)
            {
                gameObject.layer = waterTriggerLayer >= 0 ? waterTriggerLayer : 2; // Ignore Raycast
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            ThirdPersonMotor motor = ResolveMotor(other);
            if (motor != null)
            {
                activeMotorsInTrigger.Add(motor);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            ThirdPersonMotor motor = ResolveMotor(other);
            if (motor != null)
            {
                activeMotorsInTrigger.Add(motor);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            ThirdPersonMotor motor = ResolveMotor(other);
            if (motor != null)
            {
                activeMotorsInTrigger.Remove(motor);
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            bool liftedAny = false;
            if (activeMotorsInTrigger.Count > 0)
            {
                // Prune destroyed motors and apply smooth tapered lift
                var toRemove = ListPoolTemp();
                foreach (ThirdPersonMotor motor in activeMotorsInTrigger)
                {
                    if (motor == null || !motor.isActiveAndEnabled)
                    {
                        toRemove.Add(motor);
                        continue;
                    }
                    ApplyLiftIfEligible(motor);
                    liftedAny = true;
                }
                for (int i = 0; i < toRemove.Count; i++)
                {
                    activeMotorsInTrigger.Remove(toRemove[i]);
                }
                toRemove.Clear();
            }

            // Safe geometric fallback for CharacterControllers when trigger callbacks are bypassed
            if (!liftedAny)
            {
                if (cachedFallbackMotor == null)
                {
                    fallbackScanTimer -= Time.deltaTime;
                    if (fallbackScanTimer <= 0f)
                    {
                        fallbackScanTimer = 1.0f;
                        cachedFallbackMotor = FindFirstObjectByType<ThirdPersonMotor>();
                    }
                }

                if (cachedFallbackMotor != null && IsInsideColumn(cachedFallbackMotor.transform.position))
                {
                    ApplyLiftIfEligible(cachedFallbackMotor);
                }
            }
        }

        private void ApplyLiftIfEligible(ThirdPersonMotor motor)
        {
            if (motor == null) return;
            if (requireGlideOrAirborne && motor.IsGrounded && !motor.IsGliding) return;

            float relY = motor.transform.position.y - transform.position.y;
            float h01 = Mathf.Clamp01(relY / Mathf.Max(1f, maxUpdraftHeight));
            // Smooth gentle top taper so the player hovers serenely instead of shooting out abruptly
            float topTaper = 1f - Mathf.SmoothStep(0.70f, 1.0f, h01);
            float effectiveLift = liftAcceleration * Mathf.Max(0.18f, topTaper);

            // Slightly stronger gentle lift while gliding wings are open
            if (motor.IsGliding)
            {
                effectiveLift *= 1.08f;
            }

            motor.ApplyUpdraftLift(effectiveLift);
        }

        private bool IsInsideColumn(Vector3 worldPos)
        {
            Vector3 local = worldPos - transform.position;
            if (local.y < -0.5f || local.y > Mathf.Max(zoneHeight, maxUpdraftHeight)) return false;
            float horizSq = local.x * local.x + local.z * local.z;
            return horizSq <= zoneRadius * zoneRadius;
        }

        private static ThirdPersonMotor ResolveMotor(Collider col)
        {
            if (col == null) return null;
            ThirdPersonMotor motor = col.GetComponent<ThirdPersonMotor>();
            if (motor != null) return motor;
            return col.GetComponentInParent<ThirdPersonMotor>();
        }

        private void BuildSoftWindRingParticles()
        {
            var go = new GameObject("UpdraftWindRings");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 0.25f;

            proceduralParticles = go.AddComponent<ParticleSystem>();
            var main = proceduralParticles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.loop = true;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.58f);
            main.startColor = windTint;
            main.maxParticles = 72;

            var emission = proceduralParticles.emission;
            emission.enabled = true;
            emission.rateOverTime = 18f;

            var shape = proceduralParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Mathf.Max(1.0f, zoneRadius * 0.68f);
            shape.radiusThickness = 0.35f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = proceduralParticles.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.y = new ParticleSystem.MinMaxCurve(3.4f, 5.2f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);

            var colOverLife = proceduralParticles.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.68f, 0.98f, 0.96f), 0f),
                    new GradientColorKey(new Color(0.92f, 1.0f, 0.98f), 0.5f),
                    new GradientColorKey(new Color(0.75f, 0.96f, 1.0f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.72f, 0.22f),
                    new GradientAlphaKey(0.65f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            ownedParticleTexture = CreateSoftStreakTexture();
            Shader psShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (psShader == null) psShader = Shader.Find("Sprites/Default");
            ownedParticleMaterial = new Material(psShader);
            if (ownedParticleMaterial.HasProperty("_BaseMap")) ownedParticleMaterial.SetTexture("_BaseMap", ownedParticleTexture);
            if (ownedParticleMaterial.HasProperty("_BaseColor")) ownedParticleMaterial.SetColor("_BaseColor", windTint);
            if (ownedParticleMaterial.HasProperty("_Surface")) ownedParticleMaterial.SetFloat("_Surface", 1f);
            if (ownedParticleMaterial.HasProperty("_SrcBlend")) ownedParticleMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (ownedParticleMaterial.HasProperty("_DstBlend")) ownedParticleMaterial.SetFloat("_DstBlend", (float)BlendMode.One);
            if (ownedParticleMaterial.HasProperty("_ZWrite")) ownedParticleMaterial.SetFloat("_ZWrite", 0f);
            ownedParticleMaterial.renderQueue = (int)RenderQueue.Transparent;

            var pr = proceduralParticles.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = ownedParticleMaterial;
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.lengthScale = 3.2f;
            pr.velocityScale = 0.22f;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        private static Texture2D CreateSoftStreakTexture()
        {
            const int w = 32;
            const int h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - dist), 2.1f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private readonly List<ThirdPersonMotor> pruneBuffer = new List<ThirdPersonMotor>(4);
        private List<ThirdPersonMotor> ListPoolTemp()
        {
            pruneBuffer.Clear();
            return pruneBuffer;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.45f, 0.95f, 0.92f, 0.45f);
            Vector3 bottom = transform.position;
            Vector3 top = bottom + Vector3.up * zoneHeight;
            Gizmos.DrawWireSphere(bottom + Vector3.up * zoneRadius, zoneRadius);
            Gizmos.DrawWireSphere(top - Vector3.up * Mathf.Min(zoneRadius, zoneHeight * 0.5f), zoneRadius);
            Gizmos.DrawLine(bottom + Vector3.right * zoneRadius, top + Vector3.right * zoneRadius);
            Gizmos.DrawLine(bottom - Vector3.right * zoneRadius, top - Vector3.right * zoneRadius);
            Gizmos.DrawLine(bottom + Vector3.forward * zoneRadius, top + Vector3.forward * zoneRadius);
            Gizmos.DrawLine(bottom - Vector3.forward * zoneRadius, top - Vector3.forward * zoneRadius);
        }

        private void OnDestroy()
        {
            if (ownedParticleMaterial != null)
            {
                if (Application.isPlaying) Destroy(ownedParticleMaterial);
                else DestroyImmediate(ownedParticleMaterial);
            }
            if (ownedParticleTexture != null)
            {
                if (Application.isPlaying) Destroy(ownedParticleTexture);
                else DestroyImmediate(ownedParticleTexture);
            }
        }
    }
}

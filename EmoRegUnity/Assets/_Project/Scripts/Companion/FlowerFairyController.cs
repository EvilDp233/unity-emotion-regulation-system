using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmoReg
{
    public enum FairyBehaviorMode
    {
        MenuIdle = 0,
        FollowPlayer = 1,
        BreathGuidance = 2,
        LeadWayfinding = 3
    }

    /// <summary>
    /// Unified Flower Fairy companion controller.
    /// Automatically binds Blender FBX Wing_L / Wing_R transforms when present in ArtCatalog,
    /// or builds a clean stylized low-poly fallback with synchronized breathing wings, halo, and wingbeat sparkles.
    /// </summary>
    public sealed class FlowerFairyController : MonoBehaviour
    {
        public FairyBehaviorMode Mode { get; private set; } = FairyBehaviorMode.MenuIdle;
        public ArtResolutionTier ActiveAssetTier { get; private set; } = ArtResolutionTier.ProceduralFallback;
        public float BreathExpansion { get; private set; }
        public Transform LeftWing => leftWing;
        public Transform RightWing => rightWing;
        public Transform HaloRing => haloRing;
        public ParticleSystem SparkleSystem => sparkleSystem;
        public bool IsInitialized => isInitialized && leftWing != null && rightWing != null && haloRing != null && sparkleSystem != null;

        private bool isInitialized;
        private Transform visualRoot;
        private Transform leftWing;
        private Transform rightWing;
        private Transform haloRing;
        private Quaternion leftRest = Quaternion.identity;
        private Quaternion rightRest = Quaternion.identity;
        private Material glowMaterial;
        private ParticleSystem sparkleSystem;
        private Texture2D sparkleTexture;
        private readonly List<Material> ownedMaterials = new List<Material>();
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();

        private Transform followTarget;
        private Transform lookTarget;
        private Vector3 anchorPosition;
        private Vector3 leadTargetWorldPos;
        private float leadTimer;
        private float leadDuration;
        private float clock;
        private float celebrateTimer;
        private int lastWingPulse = -1;

        private void Start()
        {
            if (!isInitialized)
            {
                EnsureInitialized(null, transform.position, Mode);
            }
        }

        public void EnsureInitialized(ArtCatalog catalog, Vector3 startPosition, FairyBehaviorMode initialMode = FairyBehaviorMode.FollowPlayer)
        {
            if (IsInitialized)
            {
                anchorPosition = startPosition;
                transform.position = startPosition;
                Mode = initialMode;
                return;
            }

            GameObject existingVisual = FindPreplacedVisualChild();
            if (existingVisual != null)
            {
                BindExistingVisual(existingVisual, startPosition, initialMode);
                return;
            }

            Initialize(catalog, startPosition, initialMode);
        }

        public void BindExistingVisual(GameObject existingModel, Vector3 startPosition, FairyBehaviorMode initialMode = FairyBehaviorMode.FollowPlayer)
        {
            anchorPosition = startPosition;
            transform.position = startPosition;
            Mode = initialMode;

            visualRoot = existingModel != null ? existingModel.transform : transform;
            ActiveAssetTier = ArtResolutionTier.BoundPrefab;

            EnsureGlowMaterial();

            if (existingModel != null)
            {
                foreach (Collider col in existingModel.GetComponentsInChildren<Collider>(true))
                {
                    col.enabled = false;
                }
            }

            leftWing = FindChildByName(visualRoot, "Wing_L");
            rightWing = FindChildByName(visualRoot, "Wing_R");
            if (leftWing == null) leftWing = BuildButterflyWing(visualRoot, -1);
            if (rightWing == null) rightWing = BuildButterflyWing(visualRoot, 1);

            if (HasSymmetricYawPreviewPose(leftWing.localRotation, rightWing.localRotation))
            {
                leftRest = Quaternion.identity;
                rightRest = Quaternion.identity;
            }
            else
            {
                leftRest = leftWing.localRotation;
                rightRest = rightWing.localRotation;
            }

            if (haloRing == null)
            {
                Transform existingHalo = transform.Find("BreathingHaloRing");
                if (existingHalo != null) haloRing = existingHalo;
                else BuildBreathingHalo(transform);
            }

            if (sparkleSystem == null)
            {
                Transform existingSparkles = transform.Find("FairySparkles");
                if (existingSparkles != null) sparkleSystem = existingSparkles.GetComponent<ParticleSystem>();
                if (sparkleSystem == null) BuildSparkles(transform);
            }

            isInitialized = true;
        }

        public void Initialize(ArtCatalog catalog, Vector3 startPosition, FairyBehaviorMode initialMode = FairyBehaviorMode.FollowPlayer)
        {
            anchorPosition = startPosition;
            transform.position = startPosition;
            Mode = initialMode;

            var holder = new GameObject("FlowerFairyVisualRoot");
            holder.transform.SetParent(transform, false);
            visualRoot = holder.transform;

            EnsureGlowMaterial();

            GameObject model = ArtSlotResolver.InstantiateSlot(
                catalog,
                ArtSlotIds.CompanionFlowerFairy,
                visualRoot,
                Vector3.zero,
                Quaternion.identity,
                BuildStylizedFallbackModel,
                out ArtResolutionTier tier);
            ActiveAssetTier = tier;

            foreach (Collider col in model.GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }

            leftWing = FindChildByName(model.transform, "Wing_L");
            rightWing = FindChildByName(model.transform, "Wing_R");
            if (leftWing == null) leftWing = BuildButterflyWing(visualRoot, -1);
            if (rightWing == null) rightWing = BuildButterflyWing(visualRoot, 1);

            leftRest = leftWing.localRotation;
            rightRest = rightWing.localRotation;

            BuildBreathingHalo(visualRoot);
            BuildSparkles(visualRoot);
            isInitialized = true;
        }

        private void EnsureGlowMaterial()
        {
            if (glowMaterial != null) return;
            glowMaterial = ArtSlotResolver.CreateUrpLitMaterial(
                new Color(0.96f, 0.98f, 1.0f),
                0.2f,
                new Color(0.92f, 0.96f, 1.0f) * 1.15f);
            ownedMaterials.Add(glowMaterial);
        }

        private GameObject FindPreplacedVisualChild()
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child == null) continue;
                if (child.name == "BreathingHaloRing" || child.name == "FairySparkles") continue;
                if (FindChildByName(child, "Wing_L") != null ||
                    FindChildByName(child, "Wing_R") != null ||
                    child.GetComponentInChildren<Renderer>(true) != null)
                {
                    return child.gameObject;
                }
            }
            return null;
        }

        private static bool HasSymmetricYawPreviewPose(Quaternion leftRot, Quaternion rightRot)
        {
            Vector3 le = leftRot.eulerAngles;
            Vector3 re = rightRot.eulerAngles;
            float lx = Mathf.DeltaAngle(0f, le.x);
            float lz = Mathf.DeltaAngle(0f, le.z);
            float rx = Mathf.DeltaAngle(0f, re.x);
            float rz = Mathf.DeltaAngle(0f, re.z);
            if (Mathf.Abs(lx) > 2f || Mathf.Abs(lz) > 2f || Mathf.Abs(rx) > 2f || Mathf.Abs(rz) > 2f)
            {
                return false;
            }

            float ly = Mathf.DeltaAngle(0f, le.y);
            float ry = Mathf.DeltaAngle(0f, re.y);
            return Mathf.Abs(ly) > 1f && Mathf.Abs(ly + ry) < 3f;
        }

        public void SetFollowTarget(Transform player)
        {
            followTarget = player;
            leadTimer = 0f;
            Mode = FairyBehaviorMode.FollowPlayer;
            BreathExpansion = 0f;
        }

        public void BeginBreathGuidance(Vector3 stationAnchor, Transform observer)
        {
            anchorPosition = stationAnchor;
            lookTarget = observer;
            leadTimer = 0f;
            Mode = FairyBehaviorMode.BreathGuidance;
            BreathExpansion = 0f;
        }

        public void SetBreathState(float expansion01)
        {
            BreathExpansion = Mathf.Clamp01(expansion01);
        }

        public void EndBreathGuidance(Transform player)
        {
            followTarget = player;
            lookTarget = null;
            leadTimer = 0f;
            Mode = FairyBehaviorMode.FollowPlayer;
            BreathExpansion = 0f;
        }

        public void LeadTowardBriefly(Vector3 targetWorldPos, float duration = 4.5f)
        {
            if (sparkleSystem != null)
            {
                sparkleSystem.Emit(22);
            }

            if (Mode == FairyBehaviorMode.BreathGuidance)
            {
                return;
            }

            leadTargetWorldPos = targetWorldPos;
            leadDuration = Mathf.Max(0.5f, duration);
            leadTimer = leadDuration;
            Mode = FairyBehaviorMode.LeadWayfinding;
        }

        public void Celebrate()
        {
            celebrateTimer = 1.6f;
            if (sparkleSystem != null)
            {
                sparkleSystem.Emit(18);
            }
        }

        private void Update()
        {
            clock += Time.deltaTime;
            if (celebrateTimer > 0f)
            {
                celebrateTimer = Mathf.Max(0f, celebrateTimer - Time.deltaTime);
            }
            if (leadTimer > 0f)
            {
                leadTimer = Mathf.Max(0f, leadTimer - Time.deltaTime);
                if (leadTimer <= 0f && Mode == FairyBehaviorMode.LeadWayfinding)
                {
                    Mode = FairyBehaviorMode.FollowPlayer;
                }
            }

            UpdatePositionAndFacing(Time.deltaTime);
            UpdateWingsAndHalo();
        }

        private void UpdatePositionAndFacing(float dt)
        {
            if (Mode == FairyBehaviorMode.LeadWayfinding)
            {
                Vector3 origin = followTarget != null ? followTarget.position : anchorPosition;
                Vector3 toTarget = leadTargetWorldPos - origin;
                Vector3 flatToTarget = new Vector3(toTarget.x, 0f, toTarget.z);
                float flatDist = flatToTarget.magnitude;
                Vector3 dir = flatDist > 0.05f
                    ? flatToTarget / flatDist
                    : (followTarget != null ? followTarget.forward : transform.forward);

                float leadDist = flatDist < 3.5f
                    ? Mathf.Max(1.4f, flatDist)
                    : Mathf.Clamp(flatDist * 0.55f, 3.5f, 5.0f);

                Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
                float elapsedLead = Mathf.Max(0f, leadDuration - leadTimer);
                float loopPhase = elapsedLead * 2.4f;
                float swayLateral = Mathf.Sin(loopPhase) * 0.52f;
                float bobHeight = 2.02f + Mathf.Sin(loopPhase * 1.35f) * 0.22f;

                float tElev = flatDist > 0.1f ? Mathf.Clamp01(leadDist / flatDist) : 0f;
                Vector3 desired = origin + dir * leadDist + side * swayLateral;
                desired.y = Mathf.Lerp(origin.y, leadTargetWorldPos.y, tElev) + bobHeight;
                transform.position = Vector3.Lerp(transform.position, desired, Mathf.Clamp01(dt * 3.8f));

                Vector3 lookDir = Vector3.Distance(transform.position, desired) > 0.85f
                    ? dir
                    : (followTarget != null ? (followTarget.position - transform.position) : dir);
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), Mathf.Clamp01(dt * 5.5f));
                }
            }
            else if (Mode == FairyBehaviorMode.FollowPlayer && followTarget != null)
            {
                Vector3 desired = followTarget.position
                    + followTarget.right * 1.15f
                    + followTarget.forward * 0.55f
                    + Vector3.up * (1.72f + Mathf.Sin(clock * 1.9f) * 0.12f);
                transform.position = Vector3.Lerp(transform.position, desired, Mathf.Clamp01(dt * 4.5f));

                Vector3 lookDir = followTarget.forward;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), Mathf.Clamp01(dt * 5f));
                }
            }
            else if (Mode == FairyBehaviorMode.BreathGuidance)
            {
                Vector3 target = anchorPosition + Vector3.up * (BreathExpansion * 0.24f + Mathf.Sin(clock * 1.4f) * 0.04f);
                transform.position = Vector3.Lerp(transform.position, target, Mathf.Clamp01(dt * 6f));

                if (lookTarget != null)
                {
                    Vector3 toObserver = lookTarget.position - transform.position;
                    toObserver.y = 0f;
                    if (toObserver.sqrMagnitude > 0.01f)
                    {
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toObserver), Mathf.Clamp01(dt * 6f));
                    }
                }
            }
            else
            {
                transform.position = anchorPosition + new Vector3(
                    Mathf.Sin(clock * 0.7f) * 0.45f,
                    Mathf.Sin(clock * 1.5f) * 0.14f,
                    Mathf.Cos(clock * 0.5f) * 0.25f);
            }

            if (celebrateTimer > 0f && visualRoot != null)
            {
                visualRoot.Rotate(0f, dt * 360f, 0f, Space.Self);
            }
            else if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, Quaternion.identity, Mathf.Clamp01(dt * 8f));
            }
        }

        private void UpdateWingsAndHalo()
        {
            float beatFreq = Mode == FairyBehaviorMode.BreathGuidance
                ? 1.8f
                : (Mode == FairyBehaviorMode.LeadWayfinding ? 3.5f : 2.8f);
            float beatPhase = clock * beatFreq;
            float wingAngle = Mode == FairyBehaviorMode.BreathGuidance
                ? Mathf.Lerp(58f, 10f, BreathExpansion) + Mathf.Sin(beatPhase * Mathf.PI * 2f) * 9f
                : 24f + Mathf.Sin(beatPhase * Mathf.PI * 2f) * 28f;

            if (leftWing != null) leftWing.localRotation = leftRest * Quaternion.Euler(0f, -wingAngle, 0f);
            if (rightWing != null) rightWing.localRotation = rightRest * Quaternion.Euler(0f, wingAngle, 0f);

            if (haloRing != null)
            {
                bool showHalo = Mode == FairyBehaviorMode.BreathGuidance || Mode == FairyBehaviorMode.LeadWayfinding || celebrateTimer > 0f;
                haloRing.gameObject.SetActive(showHalo);
                float scale = Mode == FairyBehaviorMode.BreathGuidance
                    ? Mathf.Lerp(0.75f, 1.55f, BreathExpansion)
                    : 1.0f + Mathf.Sin(clock * 4f) * 0.08f;
                haloRing.localScale = Vector3.one * scale;
            }

            if (glowMaterial != null)
            {
                float intensity = Mode == FairyBehaviorMode.BreathGuidance
                    ? Mathf.Lerp(0.55f, 1.85f, BreathExpansion)
                    : (Mode == FairyBehaviorMode.LeadWayfinding ? 1.35f : 0.95f);
                glowMaterial.SetColor("_EmissionColor", new Color(0.95f, 0.98f, 1.0f) * intensity);
            }

            int pulse = Mathf.FloorToInt(beatPhase);
            if (pulse != lastWingPulse && sparkleSystem != null)
            {
                lastWingPulse = pulse;
                int count = Mode == FairyBehaviorMode.BreathGuidance
                    ? 4
                    : (Mode == FairyBehaviorMode.LeadWayfinding ? 3 : 2);
                sparkleSystem.Emit(count);
            }
        }

        private GameObject BuildStylizedFallbackModel(Transform parent)
        {
            var root = new GameObject("FlowerFairy_ProceduralFallback");
            root.transform.SetParent(parent, false);

            Material skin = OwnMat(new Color(1.0f, 0.89f, 0.80f));
            Material hair = OwnMat(new Color(0.76f, 0.50f, 0.58f));
            Material leaf = OwnMat(new Color(0.36f, 0.72f, 0.56f));
            Material petal = OwnMat(new Color(0.98f, 0.73f, 0.83f));
            Material eye = OwnMat(new Color(0.14f, 0.22f, 0.25f));

            AddPart(root.transform, "Head", PrimitiveType.Sphere, new Vector3(0f, 0.28f, 0f), new Vector3(0.24f, 0.26f, 0.23f), skin);
            AddPart(root.transform, "HairCap", PrimitiveType.Sphere, new Vector3(0f, 0.35f, -0.02f), new Vector3(0.27f, 0.20f, 0.25f), hair);
            AddPart(root.transform, "Eye_L", PrimitiveType.Sphere, new Vector3(-0.048f, 0.29f, 0.105f), new Vector3(0.022f, 0.032f, 0.015f), eye);
            AddPart(root.transform, "Eye_R", PrimitiveType.Sphere, new Vector3(0.048f, 0.29f, 0.105f), new Vector3(0.022f, 0.032f, 0.015f), eye);
            AddPart(root.transform, "Bodice", PrimitiveType.Capsule, new Vector3(0f, 0.08f, 0f), new Vector3(0.14f, 0.14f, 0.12f), leaf);

            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI * 2f / 6f;
                Transform p = AddPart(
                    root.transform,
                    "Petal_" + i,
                    PrimitiveType.Sphere,
                    new Vector3(Mathf.Sin(angle) * 0.09f, -0.06f, Mathf.Cos(angle) * 0.09f),
                    new Vector3(0.14f, 0.24f, 0.08f),
                    petal);
                p.localRotation = Quaternion.Euler(Mathf.Cos(angle) * -20f, angle * Mathf.Rad2Deg, Mathf.Sin(angle) * 20f);
            }

            for (int i = 0; i < 3; i++)
            {
                AddPart(root.transform, "Crown_" + i, PrimitiveType.Sphere, new Vector3((i - 1) * 0.075f, 0.44f, 0.03f), new Vector3(0.08f, 0.055f, 0.07f), petal);
            }

            BuildButterflyWing(root.transform, -1);
            BuildButterflyWing(root.transform, 1);
            return root;
        }

        private Transform BuildButterflyWing(Transform parent, int side)
        {
            var pivot = new GameObject(side < 0 ? "Wing_L" : "Wing_R");
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = new Vector3(side * 0.06f, 0.16f, -0.07f);

            Vector3[] outline =
            {
                Vector3.zero,
                new Vector3(0.16f, 0.34f, 0f),
                new Vector3(0.40f, 0.48f, 0f),
                new Vector3(0.56f, 0.36f, 0f),
                new Vector3(0.48f, 0.16f, 0f),
                new Vector3(0.32f, 0.06f, 0f),
                new Vector3(0.42f, -0.10f, 0f),
                new Vector3(0.32f, -0.28f, 0f),
                new Vector3(0.14f, -0.20f, 0f)
            };

            var verts = new Vector3[outline.Length];
            for (int i = 0; i < verts.Length; i++) verts[i] = new Vector3(outline[i].x * side, outline[i].y, 0f);

            var tris = new List<int>();
            for (int i = 1; i < verts.Length - 1; i++)
            {
                tris.Add(0); tris.Add(i); tris.Add(i + 1);
                tris.Add(0); tris.Add(i + 1); tris.Add(i);
            }

            var mesh = new Mesh { name = side < 0 ? "FairyWing_L" : "FairyWing_R" };
            mesh.vertices = verts;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            ownedMeshes.Add(mesh);

            var wingGo = new GameObject("WingMesh", typeof(MeshFilter), typeof(MeshRenderer));
            wingGo.transform.SetParent(pivot.transform, false);
            wingGo.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = wingGo.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = glowMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return pivot.transform;
        }

        private void BuildBreathingHalo(Transform parent)
        {
            var ringGo = new GameObject("BreathingHaloRing");
            ringGo.transform.SetParent(parent, false);
            haloRing = ringGo.transform;

            var lr = ringGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 64;
            lr.widthMultiplier = 0.025f;
            lr.sharedMaterial = glowMaterial;
            for (int i = 0; i < 64; i++)
            {
                float a = i * Mathf.PI * 2f / 64f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.56f, Mathf.Sin(a) * 0.56f + 0.14f, -0.12f));
            }
            ringGo.SetActive(false);
        }

        private void BuildSparkles(Transform parent)
        {
            var go = new GameObject("FairySparkles");
            go.transform.SetParent(parent, false);
            sparkleSystem = go.AddComponent<ParticleSystem>();
            sparkleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = sparkleSystem.main;
            main.startLifetime = 1.6f;
            main.startSpeed = 0.16f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.065f);
            main.startColor = new Color(1.0f, 0.98f, 0.88f, 0.9f);
            main.maxParticles = 64;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = sparkleSystem.emission;
            emission.enabled = false;

            var shape = sparkleSystem.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;

            sparkleTexture = new Texture2D(24, 24, TextureFormat.RGBA32, false);
            for (int y = 0; y < 24; y++)
            {
                for (int x = 0; x < 24; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(11.5f, 11.5f)) / 11.5f;
                    sparkleTexture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - d), 2f)));
                }
            }
            sparkleTexture.Apply();

            Shader psShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (psShader == null) psShader = Shader.Find("Sprites/Default");
            var psMat = new Material(psShader);
            if (psMat.HasProperty("_BaseMap")) psMat.SetTexture("_BaseMap", sparkleTexture);
            psMat.renderQueue = 3000;
            ownedMaterials.Add(psMat);
            sparkleSystem.GetComponent<ParticleSystemRenderer>().sharedMaterial = psMat;
            sparkleSystem.Play();
        }

        private Transform AddPart(Transform parent, string partName, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = partName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        private Material OwnMat(Color color)
        {
            Material m = ArtSlotResolver.CreateUrpLitMaterial(color, 0.16f);
            ownedMaterials.Add(m);
            return m;
        }

        private static Transform FindChildByName(Transform root, string targetName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == targetName) return t;
            }
            return null;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void OnDestroy()
        {
            foreach (Material m in ownedMaterials) SafeDestroy(m);
            foreach (Mesh mesh in ownedMeshes) SafeDestroy(mesh);
            SafeDestroy(sparkleTexture);
            ownedMaterials.Clear();
            ownedMeshes.Clear();
        }
    }
}

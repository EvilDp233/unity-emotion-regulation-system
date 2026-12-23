using System;
using System.Collections.Generic;
using UnityEngine;

namespace EmoReg
{
    public enum ArtResolutionTier
    {
        BoundPrefab = 1,
        ProceduralFallback = 2,
        EmptyAnchor = 3
    }

    public static class ArtSlotIds
    {
        public const string CompanionFlowerFairy = "companion.flower_fairy";
        public const string CharacterPlayer = "character.player";
        public const string PropGlowMote = "prop.glow_mote";
        public const string PropMemoryLantern = "prop.memory_lantern";
        public const string PropEchoPillar = "prop.echo_pillar";
        public const string PropScenicStone = "prop.scenic_stone";
        public const string LandmarkDawnValley = "landmark.dawn_valley";
        public const string LandmarkDuskLake = "landmark.dusk_lake";
        public const string LandmarkRainForest = "landmark.rain_forest";
        public const string LandmarkFireflyGorge = "landmark.firefly_gorge";

        public static readonly string[] AllStandardSlots =
        {
            CompanionFlowerFairy,
            CharacterPlayer,
            PropGlowMote,
            PropMemoryLantern,
            PropEchoPillar,
            PropScenicStone,
            LandmarkDawnValley,
            LandmarkDuskLake,
            LandmarkRainForest,
            LandmarkFireflyGorge
        };
    }

    [Serializable]
    public struct ArtSlotBinding
    {
        public string slotId;
        public string description;
        public GameObject prefab;
        public Vector3 scaleMultiplier;
        public Vector3 localOffset;
    }

    [CreateAssetMenu(fileName = "ArtCatalog", menuName = "EmoReg/Art Catalog")]
    public sealed class ArtCatalog : ScriptableObject
    {
        public List<ArtSlotBinding> slots = new List<ArtSlotBinding>();

        public void EnsureDefaultSlots()
        {
            if (slots == null) slots = new List<ArtSlotBinding>();
            AddIfMissing(ArtSlotIds.CompanionFlowerFairy, "P0 Blender 林间花精灵（含 Wing_L / Wing_R 骨骼）");
            AddIfMissing(ArtSlotIds.PropGlowMote, "P0 Blender 微光种子 / 星粒");
            AddIfMissing(ArtSlotIds.PropMemoryLantern, "P0 Blender 记忆花灯");
            AddIfMissing(ArtSlotIds.PropEchoPillar, "P0 Blender 回声灯柱（S2 萤火幽谷）");
            AddIfMissing(ArtSlotIds.PropScenicStone, "P0 Blender 静心观景石台");
            AddIfMissing(ArtSlotIds.LandmarkDawnValley, "P1 Blender H1 晨曦花谷拱门");
            AddIfMissing(ArtSlotIds.LandmarkDuskLake, "P1 Blender H2 暮色湖畔木栈道与灯台");
            AddIfMissing(ArtSlotIds.LandmarkRainForest, "P1 Blender S1 雨雾石阶与古灯龛");
            AddIfMissing(ArtSlotIds.LandmarkFireflyGorge, "P1 Blender S2 萤火幽谷微光拱门");
            AddIfMissing(ArtSlotIds.CharacterPlayer, "P2 可选旅人主角（未绑定时使用程序极简旅人占位）");
        }

        private void AddIfMissing(string slotId, string description)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].slotId == slotId) return;
            }

            slots.Add(new ArtSlotBinding
            {
                slotId = slotId,
                description = description,
                prefab = null,
                scaleMultiplier = Vector3.one,
                localOffset = Vector3.zero
            });
        }

        public bool TryGetBinding(string slotId, out ArtSlotBinding binding)
        {
            if (slots != null)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i].slotId == slotId)
                    {
                        binding = slots[i];
                        return true;
                    }
                }
            }

            binding = default;
            return false;
        }
    }

    public static class ArtSlotResolver
    {
        public static GameObject InstantiateSlot(
            ArtCatalog catalog,
            string slotId,
            Transform parent,
            Vector3 localPosition,
            Quaternion localRotation,
            Func<Transform, GameObject> proceduralFallback,
            out ArtResolutionTier tier)
        {
            if (catalog != null && catalog.TryGetBinding(slotId, out ArtSlotBinding binding) && binding.prefab != null)
            {
                GameObject instance = UnityEngine.Object.Instantiate(binding.prefab, parent, false);
                instance.name = binding.prefab.name + " [" + slotId + "]";
                instance.transform.localPosition = localPosition + binding.localOffset;
                instance.transform.localRotation = localRotation;
                Vector3 scale = binding.scaleMultiplier;
                if (scale.sqrMagnitude > 0.0001f)
                {
                    instance.transform.localScale = Vector3.Scale(instance.transform.localScale, scale);
                }
                tier = ArtResolutionTier.BoundPrefab;
                return instance;
            }

            if (proceduralFallback != null)
            {
                GameObject fallback = proceduralFallback(parent);
                if (fallback != null)
                {
                    fallback.transform.SetParent(parent, false);
                    fallback.transform.localPosition = localPosition;
                    fallback.transform.localRotation = localRotation;
                    tier = ArtResolutionTier.ProceduralFallback;
                    return fallback;
                }
            }

            Debug.LogWarning("[EmoReg.ArtCatalog] Slot unbound and no fallback provided: " + slotId);
            var anchor = new GameObject("EmptySlot [" + slotId + "]");
            anchor.transform.SetParent(parent, false);
            anchor.transform.localPosition = localPosition;
            anchor.transform.localRotation = localRotation;
            tier = ArtResolutionTier.EmptyAnchor;
            return anchor;
        }

        public static string BuildAuditReport(ArtCatalog catalog)
        {
            if (catalog == null)
            {
                return "ArtCatalog 缺失（全部槽位将使用二级程序占位）。";
            }

            int bound = 0;
            int fallback = 0;
            var lines = new List<string>();
            for (int i = 0; i < catalog.slots.Count; i++)
            {
                var slot = catalog.slots[i];
                bool hasPrefab = slot.prefab != null;
                if (hasPrefab) bound++; else fallback++;
                string status = hasPrefab ? "[已绑定 Prefab]" : "[程序占位回退]";
                lines.Add($"  {status} {slot.slotId} -> {(hasPrefab ? slot.prefab.name : "ProceduralFallback")} ({slot.description})");
            }

            return $"ArtCatalog 槽位审计：已绑定 {bound} / {catalog.slots.Count}，程序占位 {fallback}\n" + string.Join("\n", lines);
        }

        public static Material CreateUrpLitMaterial(Color color, float smoothness = 0.18f, Color? emission = null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            return mat;
        }

        public static Material CreateUrpUnlitMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            var mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            return mat;
        }
    }
}

using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace OptiBep
{
    internal sealed class WorldOptimizer
    {
        private readonly OptiSettings settings;
        private readonly ManualLogSource logger;
        private readonly Dictionary<UnityEngine.Object, TerrainState> states = new Dictionary<UnityEngine.Object, TerrainState>();

        public WorldOptimizer(OptiSettings settings, ManualLogSource logger)
        {
            this.settings = settings;
            this.logger = logger;
        }

        public void ApplyScene()
        {
            bool active = settings.Enabled.Value &&
                          (settings.VegetationPercent.Value < 99.9f || settings.TerrainQualityPercent.Value < 99.9f);
            if (!active)
            {
                if (states.Count > 0)
                    Restore();
                return;
            }

            Type terrainType = ReflectionUtil.FindType("UnityEngine.Terrain");
            if (terrainType == null)
                return;

            UnityEngine.Object[] terrains = ReflectionUtil.FindObjects(terrainType);
            float vegetation = Mathf.Clamp(settings.VegetationPercent.Value, 0f, 100f) / 100f;
            float quality = Mathf.Clamp(settings.TerrainQualityPercent.Value, 0f, 100f) / 100f;

            for (int i = 0; i < terrains.Length; i++)
            {
                UnityEngine.Object terrain = terrains[i];
                if (terrain == null)
                    continue;

                TerrainState state;
                if (!states.TryGetValue(terrain, out state))
                {
                    state = new TerrainState(terrain);
                    states.Add(terrain, state);
                }

                state.Apply(terrain, vegetation, quality);
            }

            RemoveDestroyedEntries();
        }

        public void Restore()
        {
            foreach (KeyValuePair<UnityEngine.Object, TerrainState> pair in states)
            {
                if (pair.Key != null)
                    pair.Value.Restore(pair.Key);
            }
            states.Clear();
        }

        private void RemoveDestroyedEntries()
        {
            List<UnityEngine.Object> dead = null;
            foreach (KeyValuePair<UnityEngine.Object, TerrainState> pair in states)
            {
                if (pair.Key != null)
                    continue;
                if (dead == null)
                    dead = new List<UnityEngine.Object>();
                dead.Add(pair.Key);
            }

            if (dead == null)
                return;

            for (int i = 0; i < dead.Count; i++)
                states.Remove(dead[i]);
        }

        private sealed class TerrainState
        {
            private readonly object detailDistance;
            private readonly object detailDensity;
            private readonly object treeDistance;
            private readonly object billboardDistance;
            private readonly object drawTrees;
            private readonly object heightmapPixelError;
            private readonly object basemapDistance;
            private readonly object heightmapMaximumLOD;
            private readonly object treeMaximumFullLODCount;

            public TerrainState(UnityEngine.Object terrain)
            {
                detailDistance = ReflectionUtil.GetMember(terrain, "detailObjectDistance");
                detailDensity = ReflectionUtil.GetMember(terrain, "detailObjectDensity");
                treeDistance = ReflectionUtil.GetMember(terrain, "treeDistance");
                billboardDistance = ReflectionUtil.GetMember(terrain, "treeBillboardDistance");
                drawTrees = ReflectionUtil.GetMember(terrain, "drawTreesAndFoliage");
                heightmapPixelError = ReflectionUtil.GetMember(terrain, "heightmapPixelError");
                basemapDistance = ReflectionUtil.GetMember(terrain, "basemapDistance");
                heightmapMaximumLOD = ReflectionUtil.GetMember(terrain, "heightmapMaximumLOD");
                treeMaximumFullLODCount = ReflectionUtil.GetMember(terrain, "treeMaximumFullLODCount");
            }

            public void Apply(UnityEngine.Object terrain, float vegetation, float quality)
            {
                SetScaledFloat(terrain, "detailObjectDistance", detailDistance, vegetation);
                SetScaledFloat(terrain, "detailObjectDensity", detailDensity, vegetation);
                SetScaledFloat(terrain, "treeDistance", treeDistance, vegetation);
                SetScaledFloat(terrain, "treeBillboardDistance", billboardDistance, Mathf.Max(0.10f, vegetation));

                if (drawTrees is bool)
                    ReflectionUtil.SetMember(terrain, "drawTreesAndFoliage", vegetation > 0.01f && (bool)drawTrees);

                ApplyTerrainGeometry(terrain, quality);
            }

            public void Restore(UnityEngine.Object terrain)
            {
                RestoreMember(terrain, "detailObjectDistance", detailDistance);
                RestoreMember(terrain, "detailObjectDensity", detailDensity);
                RestoreMember(terrain, "treeDistance", treeDistance);
                RestoreMember(terrain, "treeBillboardDistance", billboardDistance);
                RestoreMember(terrain, "drawTreesAndFoliage", drawTrees);
                RestoreMember(terrain, "heightmapPixelError", heightmapPixelError);
                RestoreMember(terrain, "basemapDistance", basemapDistance);
                RestoreMember(terrain, "heightmapMaximumLOD", heightmapMaximumLOD);
                RestoreMember(terrain, "treeMaximumFullLODCount", treeMaximumFullLODCount);
            }

            private void ApplyTerrainGeometry(UnityEngine.Object terrain, float quality)
            {
                if (heightmapPixelError != null)
                {
                    try
                    {
                        float original = Convert.ToSingle(heightmapPixelError);
                        float potato = Mathf.Max(original, 200f);
                        float value = Mathf.Lerp(potato, original, quality);
                        ReflectionUtil.SetMember(terrain, "heightmapPixelError", value);
                    }
                    catch { }
                }

                if (basemapDistance != null)
                {
                    try
                    {
                        float original = Convert.ToSingle(basemapDistance);
                        float scale = Mathf.Lerp(0.10f, 1f, quality);
                        ReflectionUtil.SetMember(terrain, "basemapDistance", original * scale);
                    }
                    catch { }
                }

                if (heightmapMaximumLOD != null)
                {
                    try
                    {
                        int original = Convert.ToInt32(heightmapMaximumLOD);
                        int extra = Mathf.RoundToInt((1f - quality) * 2f);
                        ReflectionUtil.SetMember(terrain, "heightmapMaximumLOD", Mathf.Clamp(original + extra, 0, 4));
                    }
                    catch { }
                }

                if (treeMaximumFullLODCount != null)
                {
                    try
                    {
                        int original = Convert.ToInt32(treeMaximumFullLODCount);
                        int value = Mathf.Max(0, Mathf.RoundToInt(original * quality));
                        ReflectionUtil.SetMember(terrain, "treeMaximumFullLODCount", value);
                    }
                    catch { }
                }
            }

            private static void SetScaledFloat(UnityEngine.Object terrain, string member, object original, float multiplier)
            {
                if (original == null)
                    return;

                try
                {
                    float value = Convert.ToSingle(original) * multiplier;
                    ReflectionUtil.SetMember(terrain, member, value);
                }
                catch { }
            }

            private static void RestoreMember(UnityEngine.Object terrain, string member, object original)
            {
                if (original != null)
                    ReflectionUtil.SetMember(terrain, member, original);
            }
        }
    }
}

using UnityEngine;
using GUILayout = OptiBep.CompatGUILayout;

namespace OptiBep
{
    public sealed class WorldPage : IMenuPage
    {
        public string Id { get { return "world"; } }
        public string Label { get { return "WORLD"; } }

        public void Draw(MenuContext c)
        {
            bool changed = false;

            GUILayout.Label("DISTANCE CULLING", c.Theme.Section);
            bool spatialChanged = false;
            spatialChanged |= OptiControls.DistanceCulling(c);
            spatialChanged |= OptiControls.Toggle(c, "Cull Skinned Meshes", c.Settings.DistanceCullSkinnedMeshes);
            GUILayout.Label(c.Optimizer.DistanceCullingStatus, c.Theme.SubtitleLeft);

            GuiLayout.VerticalSpace(10f);
            GUILayout.Label("TERRAIN / VEGETATION", c.Theme.Section);
            bool worldChanged = false;
            worldChanged |= OptiControls.PercentSlider(c, "Vegetation / Terrain Details", c.Settings.VegetationPercent);
            worldChanged |= OptiControls.PercentSlider(c, "Terrain Geometry Quality", c.Settings.TerrainQualityPercent);
            GUILayout.Label("Lower terrain quality raises heightmap error and shortens basemap distance.", c.Theme.SubtitleLeft);

            GuiLayout.VerticalSpace(10f);
            GUILayout.Label("ANIMATION DISTANCE / CPU", c.Theme.Section);
            spatialChanged |= OptiControls.Toggle(c, "Cull Offscreen Animations", c.Settings.CullOffscreenAnimations);
            spatialChanged |= OptiControls.Toggle(c, "Distance Animation Optimization", c.Settings.AnimationDistanceOptimization);
            spatialChanged |= OptiControls.AnimationDistance(c, "Full animation distance", c.Settings.AnimationFullRateDistance, 10f, 500f, 5f);
            spatialChanged |= OptiControls.AnimationDistance(c, "Hard-freeze distance", c.Settings.AnimationFreezeDistance, 25f, 1000f, 5f);
            spatialChanged |= OptiControls.Toggle(c, "Aggressive: Hard Freeze Far Animations", c.Settings.HardFreezeFarAnimations);
            spatialChanged |= OptiControls.Toggle(c, "Protect Root Motion Animations", c.Settings.ProtectRootMotionAnimations);
            GUILayout.Label(c.Optimizer.AnimationStatus, c.Theme.SubtitleLeft);
            GUILayout.Label("Unity Animator culling is visibility-based; visible far characters may keep animating unless Hard Freeze is enabled.", c.Theme.SubtitleLeft);
            GUILayout.Label("Hard Freeze only targets animators the spatial manager considers safe.", c.Theme.SubtitleLeft);

            if (spatialChanged)
                c.Optimizer.ApplySpatialNow();
            if (worldChanged)
                c.Optimizer.ApplyWorldNow();

            changed |= spatialChanged || worldChanged;
            if (changed)
                c.MarkChanged(false);
        }
    }
}

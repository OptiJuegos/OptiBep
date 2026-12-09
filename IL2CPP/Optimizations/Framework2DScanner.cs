using System;
using System.Collections.Generic;
using UnityEngine;

namespace OptiBep
{
    // Registry of known Unity 2D render and animation integrations. Finding a
    // class means the integration is loaded, NOT that it is active or expensive.
    // Only UnityEngine.Object-derived types can be enumerated by Unity; managed
    // draw trees (Futile, etc.) require a separate, explicit adapter.
    internal sealed class Framework2DScanner
    {
        internal sealed class Entry
        {
            internal readonly string Name;
            internal readonly string Role;
            internal readonly string[] Signatures;
            internal int LoadedTypes;
            internal int SceneComponents;
            internal int UncountableTypes;

            internal Entry(string name, string role, params string[] signatures)
            {
                Name = name;
                Role = role;
                Signatures = signatures;
            }
        }

        internal sealed class Snapshot
        {
            internal readonly Entry[] Entries;
            internal int SceneRendererComponents;
            internal int ThirdPartyComponents;
            internal int LoadedFrameworks;

            internal Snapshot(Entry[] entries) { Entries = entries; }

            // Pure inventory threshold, not a CPU/GPU measurement.
            internal bool HighComponentCount
            {
                get { return SceneRendererComponents >= 750 || ThirdPartyComponents >= 250; }
            }
        }

        internal Snapshot Scan()
        {
            Entry[] entries =
            {
                new Entry("Unity renderers", "Render",
                    "UnityEngine.SpriteRenderer", "UnityEngine.MeshRenderer",
                    "UnityEngine.SkinnedMeshRenderer", "UnityEngine.LineRenderer",
                    "UnityEngine.TrailRenderer"),
                new Entry("Unity 2D Tilemap", "Tiles",
                    "UnityEngine.Tilemaps.TilemapRenderer"),
                new Entry("Unity SpriteShape", "Shapes",
                    "UnityEngine.U2D.SpriteShape.SpriteShapeController"),
                new Entry("Unity 2D Animation", "Skinning",
                    "UnityEngine.U2D.Animation.SpriteSkin"),
                new Entry("Unity Pixel Perfect", "Camera",
                    "UnityEngine.U2D.PixelPerfectCamera"),
                new Entry("Unity UI", "UI",
                    "UnityEngine.UI.Image", "UnityEngine.UI.RawImage"),
                new Entry("2D Toolkit (tk2d)", "Sprites",
                    "tk2dSprite", "tk2dAnimatedSprite", "tk2dSlicedSprite"),
                new Entry("Spine", "Skeletal animation",
                    "Spine.Unity.SkeletonAnimation",
                    "Spine.Unity.SkeletonGraphic",
                    "Spine.Unity.SkeletonMecanim"),
                new Entry("NGUI", "UI",
                    "UISprite", "UITexture", "UIPanel"),
                new Entry("DragonBones", "Skeletal animation",
                    "DragonBones.UnityArmatureComponent"),
                new Entry("Anima2D", "Sprite deformation",
                    "Anima2D.SpriteMeshInstance"),
                new Entry("FairyGUI", "UI",
                    "FairyGUI.UIPanel", "FairyGUI.UIContentScaler"),
                new Entry("Futile", "Managed draw tree",
                    "Futile", "FStage")
            };
            Snapshot snapshot = new Snapshot(entries);

            for (int i = 0; i < entries.Length; i++)
            {
                Entry entry = entries[i];
                HashSet<Type> seen = new HashSet<Type>();
                for (int j = 0; j < entry.Signatures.Length; j++)
                {
                    Type type = FindType(entry.Signatures[j]);
                    if (type == null || !seen.Add(type)) continue;
                    entry.LoadedTypes++;
                    // Non-Unity objects cannot be found using FindObjectsOfType.
                    if (!typeof(UnityEngine.Object).IsAssignableFrom(type))
                    {
                        entry.UncountableTypes++;
                        continue;
                    }
                    try { entry.SceneComponents += ReflectionUtil.FindObjects(type).Length; }
                    catch { /* Report loaded class without inventing an instance count. */ }
                }
                if (entry.LoadedTypes == 0) continue;
                snapshot.LoadedFrameworks++;
                if (i == 0 || i == 1 || i == 2)
                    snapshot.SceneRendererComponents += entry.SceneComponents;
                if (i == 6 || i == 7 || i == 8 || i == 9 || i == 10)
                    snapshot.ThirdPartyComponents += entry.SceneComponents;
            }
            return snapshot;
        }

        private static Type FindType(string name)
        {
            // Generated IL2CPP wrappers sometimes prefix the original type name.
            return ReflectionUtil.FindType(name) ??
                ReflectionUtil.FindType("Il2Cpp" + name) ??
                ReflectionUtil.FindType("Il2Cpp." + name);
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace OptiBep
{
    // Snapshot-only adapter for Futile; never modifies layers, materials or textures.
    // Live layers are not synonymous with GPU draw calls, and atlas pixels are not VRAM.
    internal static class FutileRenderInventory
    {
        private const int MaxStages = 32;
        private const int MaxLayers = 16000;
        private const int MaxAtlases = 2048;
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        internal static void Scan(Type futile, FutileSceneScanner.Result result)
        {
            try { ScanLayers(futile, result); }
            catch (Exception ex) { result.LayerError = ex.GetType().Name; }
            try { ScanAtlases(futile, result); }
            catch (Exception ex) { result.AtlasError = ex.GetType().Name; }
        }

        private static void ScanLayers(Type futile, FutileSceneScanner.Result result)
        {
            MethodInfo countMethod = futile.GetMethod("GetStageCount", Static, null, Type.EmptyTypes, null);
            MethodInfo stageMethod = futile.GetMethod("GetStageAt", Static, null, new[] { typeof(int) }, null);
            if (countMethod == null || stageMethod == null) return;
            int stages = Convert.ToInt32(countMethod.Invoke(null, null));
            int limit = Math.Min(Math.Max(stages, 0), MaxStages);
            if (stages > limit) result.LayerTruncated = true;
            HashSet<object> materials = new HashSet<object>();
            HashSet<string> shaders = new HashSet<string>(StringComparer.Ordinal);
            HashSet<object> usedAtlases = new HashSet<object>();
            Dictionary<string, int> shaderLayers = new Dictionary<string, int>(StringComparer.Ordinal);
            int visitedLayers = 0;

            for (int i = 0; i < limit; i++)
            {
                object stage;
                try { stage = stageMethod.Invoke(null, new object[] { i }); }
                catch { continue; }
                object renderer = Get(stage, "_renderer");
                if (renderer == null) continue;
                object allList = Get(renderer, "_allLayers");
                object liveList = Get(renderer, "_liveLayers");
                object cachedList = Get(renderer, "_cachedLayers");
                if (allList == null && liveList == null && cachedList == null) continue;
                result.LayerDataAccessible = true;
                result.TotalRenderLayers += Count(allList);
                result.LiveRenderLayers += Count(liveList);
                result.CachedRenderLayers += Count(cachedList);

                // Inspect the all-layers pool once per stage, rather than counting
                // live/cached instances twice. Active counts remain separate.
                IEnumerable all = allList as IEnumerable;
                if (all == null) continue;
                try
                {
                    foreach (object layer in all)
                    {
                        if (visitedLayers++ >= MaxLayers)
                        {
                            result.LayerTruncated = true;
                            break;
                        }
                        if (layer == null) continue;
                        object material = Get(layer, "_material");
                        if (material != null) materials.Add(material);
                        object atlas = Get(layer, "_atlas");
                        if (atlas != null) usedAtlases.Add(atlas);
                        object shader = Get(layer, "_shader");
                        if (shader == null) continue;
                        string name = Convert.ToString(Get(shader, "name"));
                        if (String.IsNullOrEmpty(name)) name = shader.GetType().Name;
                        shaders.Add(name);
                        int current;
                        shaderLayers.TryGetValue(name, out current);
                        shaderLayers[name] = current + 1;
                    }
                }
                catch { result.LayerTruncated = true; }
                if (result.LayerTruncated && visitedLayers >= MaxLayers) break;
            }
            result.UniqueLayerMaterials = materials.Count;
            result.UniqueLayerShaders = shaders.Count;
            result.UsedLayerAtlases = usedAtlases.Count;
            result.TopLayerShaders = Top(shaderLayers, 4);
        }

        private static void ScanAtlases(Type futile, FutileSceneScanner.Result result)
        {
            FieldInfo field = futile.GetField("atlasManager", Static);
            object manager = field == null ? null : field.GetValue(null);
            object entries = Get(manager, "_atlases");
            if (entries == null) return;
            IEnumerable all = entries as IEnumerable;
            if (all == null) return;
            result.AtlasDataAccessible = true;
            HashSet<Texture> textures = new HashSet<Texture>();
            List<KeyValuePair<string, long>> largest = new List<KeyValuePair<string, long>>();
            int inspected = 0;
            try
            {
                foreach (object atlas in all)
                {
                    if (inspected++ >= MaxAtlases) { result.AtlasTruncated = true; break; }
                    if (atlas == null) continue;
                    result.AtlasCount++;
                    result.AtlasElements += Count(Get(atlas, "_elements"));
                    Texture texture = Get(atlas, "_texture") as Texture;
                    if (texture == null || !textures.Add(texture)) continue;
                    result.UniqueAtlasTextures++;
                    int width, height;
                    try { width = texture.width; height = texture.height; }
                    catch { continue; }
                    if (width <= 0 || height <= 0) continue;
                    long pixels = (long)width * height;
                    // Always described as a 32-bit RGBA pixel equivalent, NOT
                    // allocated VRAM (compression, mips, residency and copies differ).
                    result.AtlasRgba32EquivalentBytes += pixels * 4L;
                    string name = Convert.ToString(Get(atlas, "_name"));
                    if (String.IsNullOrEmpty(name)) name = "(unnamed)";
                    object format = Get(texture, "format");
                    string label = name + " " + width + "x" + height +
                        (format == null ? "" : " " + format);
                    largest.Add(new KeyValuePair<string, long>(label, pixels));
                }
            }
            catch { result.AtlasTruncated = true; }
            largest.Sort(delegate(KeyValuePair<string, long> a, KeyValuePair<string, long> b)
            {
                int size = b.Value.CompareTo(a.Value);
                return size == 0 ? String.CompareOrdinal(a.Key, b.Key) : size;
            });
            List<string> summary = new List<string>();
            for (int i = 0; i < largest.Count && i < 4; i++) summary.Add(largest[i].Key);
            result.TopAtlasTextures = String.Join(", ", summary.ToArray());
        }

        private static string Top(Dictionary<string, int> groups, int limit)
        {
            List<KeyValuePair<string, int>> values = new List<KeyValuePair<string, int>>(groups);
            values.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> b)
            {
                int order = b.Value.CompareTo(a.Value);
                return order == 0 ? String.CompareOrdinal(a.Key, b.Key) : order;
            });
            List<string> summary = new List<string>();
            for (int i = 0; i < values.Count && i < limit; i++)
                summary.Add(values[i].Key + ": " + values[i].Value);
            return String.Join(", ", summary.ToArray());
        }

        private static object Get(object target, string name)
        {
            if (target == null) return null;
            try { return ReflectionUtil.GetMember(target, name); }
            catch { return null; }
        }

        private static int Count(object list)
        {
            if (list == null) return 0;
            ICollection collection = list as ICollection;
            if (collection != null) return collection.Count;
            object value = Get(list, "Count") ?? Get(list, "Length");
            try { return value == null ? 0 : Math.Max(0, Convert.ToInt32(value)); }
            catch { return 0; }
        }
    }
}

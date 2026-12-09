using UnityEngine;
using GUILayout = OptiBep.CompatGUILayout;

namespace OptiBep
{
    public static class RenderScaleSelector
    {
        private static readonly string[] Names = { "Automatic", "URP / LWRP", "HDRP", "Built-in RT", "Dynamic res." };
        private static readonly InternalResolutionMethod[] Methods = {
            InternalResolutionMethod.Automatic, InternalResolutionMethod.Pipeline, InternalResolutionMethod.Hdrp,
            InternalResolutionMethod.RenderTexture, InternalResolutionMethod.DynamicResolution
        };

        public static InternalResolutionMethod Draw(InternalResolutionMethod selected, OptiTheme theme)
        {
            GUILayout.Label("Internal resolution method", theme.Label);
            InternalResolutionMethod result = selected;
            for (int row = 0; row < 2; row++)
            {
                GUILayout.BeginHorizontal();
                for (int i = row * 3; i < (row + 1) * 3 && i < Methods.Length; i++)
                    if (GUILayout.Button(Names[i], selected == Methods[i] ? theme.ButtonOn : theme.Button))
                        result = Methods[i];
                GUILayout.EndHorizontal();
            }
            string hint;
            switch (result)
            {
                case InternalResolutionMethod.Pipeline:
                    hint = "Uses the active pipeline's renderScale. Requires a compatible URP / LWRP asset.";
                    break;
                case InternalResolutionMethod.Hdrp:
                    hint = "Uses HDRP software resolution. Changing the percentage can briefly rebuild the pipeline.";
                    break;
                case InternalResolutionMethod.RenderTexture:
                    hint = "Built-in renderer only. Skips game-owned targets, split-screen and complex camera stacks.";
                    break;
                case InternalResolutionMethod.DynamicResolution:
                    hint = "Experimental request: may have no effect without game / graphics API support.";
                    break;
                default:
                    hint = "Detects the render pipeline. Game-owned targets may require support from the game.";
                    break;
            }
            GUILayout.Label(hint, theme.SubtitleLeft);
            return result;
        }
    }
}

using System;
using System.Collections.Generic;
using OptiBep;
using UnityEngine;
using BepInEx.Logging;

public static class FutileAtlasOptimizerTests
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception("FAIL: " + message);
    }

    public static void Run()
    {
        OptiSettings settings = new OptiSettings();
        Time.unscaledTime = 0f;
        ManualLogSource log = new ManualLogSource();
        Texture first = new Texture { filterMode = FilterMode.Trilinear };
        Texture second = new Texture { filterMode = FilterMode.Bilinear };
        Texture outside = new Texture { filterMode = FilterMode.Trilinear };
        Futile.atlasManager = new FAtlasManager();
        Futile.atlasManager._atlases.Add(new FAtlas { _texture = first });
        Futile.atlasManager._atlases.Add(new FAtlas { _texture = second });
        FutileAtlasOptimizer module = new FutileAtlasOptimizer(settings, log);

        module.ApplyNow();
        Require(first.filterMode == FilterMode.Trilinear && module.ModifiedTextures == 0,
            "Default mode leaves textures intact");

        settings.FutileAtlasFiltering.Value = FutileAtlasFilter.Point;
        module.ApplyNow();
        Require(first.filterMode == FilterMode.Point && second.filterMode == FilterMode.Point &&
            outside.filterMode == FilterMode.Trilinear && module.ModifiedTextures == 2,
            "Point sampling changes only tracked Futile atlas textures");

        Texture late = new Texture { filterMode = FilterMode.Trilinear };
        Futile.atlasManager._atlases.Add(new FAtlas { _texture = late });
        Time.unscaledTime = 6f;
        module.Update();
        Require(late.filterMode == FilterMode.Point && module.ModifiedTextures == 3,
            "A new atlas is discovered and its original filter is saved");

        settings.FutileAtlasFiltering.Value = FutileAtlasFilter.Bilinear;
        module.ApplyNow();
        Require(first.filterMode == FilterMode.Bilinear && late.filterMode == FilterMode.Bilinear,
            "Switching modes updates current atlases without overwriting baselines");

        settings.FutileAtlasFiltering.Value = FutileAtlasFilter.Original;
        module.ApplyNow();
        Require(first.filterMode == FilterMode.Trilinear &&
            second.filterMode == FilterMode.Bilinear &&
            late.filterMode == FilterMode.Trilinear && module.ModifiedTextures == 0,
            "Original restores each captured filter mode");

        settings.FutileAtlasFiltering.Value = FutileAtlasFilter.Point;
        module.ApplyNow();
        settings.Enabled.Value = false;
        module.Update();
        Require(first.filterMode == FilterMode.Trilinear && second.filterMode == FilterMode.Bilinear,
            "Global OptiBep disable restores original game textures");

        settings.Enabled.Value = true;
        settings.FutileAtlasFiltering.Value = FutileAtlasFilter.Point;
        module.ApplyNow();
        module.Restore();
        Require(module.ModifiedTextures == 0 && first.filterMode == FilterMode.Trilinear,
            "Shutdown restore clears all owned overrides");
        Console.WriteLine("PASS: Futile atlas visual filtering, new atlas detection, isolation and restoration");
    }
}

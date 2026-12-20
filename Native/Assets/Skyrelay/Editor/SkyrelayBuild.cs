using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build.Reporting;
using UnityEditor.Build;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.OpenXR;

namespace Skyrelay.EditorTools
{
    public static class SkyrelayBuild
    {
        const string ProductName = "云海哨塔";
        const string PackageName = "com.fuguangtao.skyrelay";

        static void ConfigureIconImporter(string path, bool alpha)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            bool changed = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
            if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (importer.alphaIsTransparency != alpha) { importer.alphaIsTransparency = alpha; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (changed) importer.SaveAndReimport();
        }

        static void ApplyAndroidIcons(Texture2D composite, Texture2D bg, Texture2D fg)
        {
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { composite }, IconKind.Application);
            PlayerSettings.SetIcons(NamedBuildTarget.Android, new[] { composite }, IconKind.Application);
            var adaptive = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive);
            if (adaptive != null && adaptive.Length > 0)
            {
                for (int i = 0; i < adaptive.Length; i++)
                {
                    if (adaptive[i].maxLayerCount >= 3)
                        adaptive[i].SetTextures(new[] { bg, fg, fg });
                    else
                        adaptive[i].SetTextures(new[] { bg, fg });
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive, adaptive);
            }
        }

        [MenuItem("Skyrelay/Configure Android Player")]
        public static void ConfigureAndroidPlayer()
        {
            PlayerSettings.productName = ProductName;
            const string compositePath = "Assets/Skyrelay/Tower.png";
            const string bgPath = "Assets/Skyrelay/Icons/SkyrelayIconBg.png";
            const string fgPath = "Assets/Skyrelay/Icons/SkyrelayIconFg.png";
            ConfigureIconImporter(compositePath, false);
            ConfigureIconImporter(bgPath, false);
            ConfigureIconImporter(fgPath, true);
            var tower = AssetDatabase.LoadAssetAtPath<Texture2D>(compositePath);
            var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(bgPath);
            var fg = AssetDatabase.LoadAssetAtPath<Texture2D>(fgPath);
            if (!tower || !bg || !fg) throw new Exception("Missing Skyrelay launcher artwork");
            ApplyAndroidIcons(tower, bg, fg);
            PlayerSettings.companyName = "Skyrelay";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.buildApkPerCpuArchitecture = false;
        }

        static void ConfigureOpenXRFeatures()
        {
            FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
            OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (settings == null) throw new Exception("Android OpenXR settings not found");
            foreach (UnityEngine.XR.OpenXR.Features.OpenXRFeature feature in settings.GetFeatures())
            {
                if (feature == null) continue;
                bool enable = feature.name.StartsWith("HandTracking ") ||
                    feature.name.StartsWith("HandInteractionProfile ") || feature.name.StartsWith("PICOFeature ") ||
                    feature.name.StartsWith("PICO4UltraControllerProfile ") ||
                    feature.name.StartsWith("PICO4ControllerProfile ") ||
                    feature.name.StartsWith("PICONeo3ControllerProfile ");
                feature.enabled = enable;
                EditorUtility.SetDirty(feature);
            }
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Skyrelay/Export Android Gradle Project")]
        public static void ExportAndroidGradleProjectMenu()
        {
            ExportAndroidGradleProject(Path.Combine(Directory.GetCurrentDirectory(), "Build", "SkyrelayAndroid"));
        }

        public static void ExportAndroidGradleProjectCommandLine()
        {
            string output = Environment.GetEnvironmentVariable("SKYRELAY_GRADLE_OUTPUT");
            if (string.IsNullOrEmpty(output)) output = Path.Combine(Directory.GetCurrentDirectory(), "Build", "SkyrelayAndroid");
            ExportAndroidGradleProject(output);
        }

        public static void ExportAndroidGradleProject(string outputPath)
        {
            ConfigureAndroidPlayer();
            ConfigureOpenXRFeatures();
            string version = Environment.GetEnvironmentVariable("SKYRELAY_VERSION");
            string code = Environment.GetEnvironmentVariable("SKYRELAY_VERSION_CODE");
            PlayerSettings.bundleVersion = string.IsNullOrEmpty(version) ? "0.2.14" : version;
            PlayerSettings.Android.bundleVersionCode = string.IsNullOrEmpty(code) ? 15 : int.Parse(code);
            Directory.CreateDirectory(outputPath);
            EditorUserBuildSettings.exportAsGoogleAndroidProject = true;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                target = BuildTarget.Android,
                locationPathName = outputPath,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new Exception("Android Gradle export failed: " + report.summary.result);
            }
            Debug.Log("Exported Android Gradle project to " + outputPath);
        }
    }
}

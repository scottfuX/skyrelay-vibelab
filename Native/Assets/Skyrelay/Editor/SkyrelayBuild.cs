using System;
using System.IO;
using System.Linq;
using UnityEditor;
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

        [MenuItem("Skyrelay/Configure Android Player")]
        public static void ConfigureAndroidPlayer()
        {
            PlayerSettings.productName = ProductName;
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
                bool enable = feature.name.StartsWith("PICOFeature ") ||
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
            PlayerSettings.bundleVersion = string.IsNullOrEmpty(version) ? "0.2.1" : version;
            PlayerSettings.Android.bundleVersionCode = string.IsNullOrEmpty(code) ? 2 : int.Parse(code);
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

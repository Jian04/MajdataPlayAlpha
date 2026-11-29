#if UNITY_EDITOR && UNITY_ANDROID
using System;
using System.IO;
using UnityEditor.Android;

namespace MajdataPlay.Editor
{
    public static class AndroidLocalExport
    {
        public static void Export()
        {
            var tools = Environment.GetEnvironmentVariable("MAJPLAY_ANDROID_TOOLS");
            var sdk = AndroidExternalToolsSettings.sdkRootPath;
            var ndk = AndroidExternalToolsSettings.ndkRootPath;
            var jdk = AndroidExternalToolsSettings.jdkRootPath;
            try
            {
                AndroidExternalToolsSettings.sdkRootPath = Path.Combine(tools, "SDK");
                AndroidExternalToolsSettings.ndkRootPath = Path.Combine(tools, "NDK");
                AndroidExternalToolsSettings.jdkRootPath = Path.Combine(tools, "OpenJDK");
                AlphaMobileRelease.ExportAndroidProject();
            }
            finally
            {
                AndroidExternalToolsSettings.sdkRootPath = Directory.Exists(sdk) ? sdk : string.Empty;
                AndroidExternalToolsSettings.ndkRootPath = Directory.Exists(ndk) ? ndk : string.Empty;
                AndroidExternalToolsSettings.jdkRootPath = Directory.Exists(jdk) ? jdk : string.Empty;
            }
        }
    }
}
#endif

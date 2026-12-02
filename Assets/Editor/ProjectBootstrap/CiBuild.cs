using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace ProjectBootstrap
{
    // 中文界面要的字形：Roboto SDF 里没有汉字，运行时光靠系统字体回退不可靠
    // （不少机型的系统字体名对 Unity 不可见，结果就是满屏方框）。这里在构建时把
    // Noto Sans SC 导入，生成一份动态 TMP 字体资产，并挂成所有字体资产的回退，
    // 汉字缺字时由它按需栅格化，APK 只多 8 MB 字体文件。
    public static class LocalizationSetup
    {
        const string FontPath = "Assets/_Project/Fonts/NotoSansSC-Regular.otf";
        const string AssetPath = "Assets/_Project/Fonts/NotoSansSC SDF.asset";
        const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        // Invoke with: -executeMethod ProjectBootstrap.LocalizationSetup.Apply
        public static void Apply()
        {
            var source = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (source == null)
            {
                Debug.LogError($"[Loc] 找不到中文字体 {FontPath}，中文会显示成方框");
                return;
            }

            var cjk = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath);
            if (cjk == null)
            {
                cjk = TMP_FontAsset.CreateFontAsset(source, 48, 5, GlyphRenderMode.SDFAA, 1024, 1024,
                    AtlasPopulationMode.Dynamic, true);
                if (cjk == null)
                {
                    Debug.LogError("[Loc] 生成 TMP 字体资产失败");
                    return;
                }
                cjk.name = "NotoSansSC SDF";
                AssetDatabase.CreateAsset(cjk, AssetPath);
                // 图集和材质是资产里的子对象，不单独存会在重新导入时丢。
                foreach (var texture in cjk.atlasTextures)
                {
                    if (texture != null)
                        AssetDatabase.AddObjectToAsset(texture, cjk);
                }
                if (cjk.material != null)
                    AssetDatabase.AddObjectToAsset(cjk.material, cjk);
                Debug.Log($"[Loc] 生成 {AssetPath}");
            }

            cjk.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            EditorUtility.SetDirty(cjk);

            AddFallbackEverywhere(cjk);
            AssetDatabase.SaveAssets();
        }

        // TMP 设置里的全局回退表，以及每个字体资产自己的回退表：两条路都铺上，
        // 不管文本用的是 Roboto Regular、Roboto Medium 还是图标字体，缺汉字都能回退。
        static void AddFallbackEverywhere(TMP_FontAsset cjk)
        {
            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
            if (settings != null)
                AddTo(settings, "m_fallbackFontAssets", cjk);

            foreach (var guid in AssetDatabase.FindAssets("t:TMP_FontAsset"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path == AssetPath)
                    continue;
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (font != null)
                    AddTo(font, "m_FallbackFontAssetTable", cjk);
            }
        }

        // 用 SerializedObject 改私有列表，TMP 的版本差异下都不会因为字段访问权限编译不过。
        static void AddTo(Object target, string field, TMP_FontAsset cjk)
        {
            var so = new SerializedObject(target);
            var list = so.FindProperty(field);
            if (list == null)
            {
                Debug.LogWarning($"[Loc] {target.name} 没有 {field}");
                return;
            }
            for (var i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == cjk)
                    return;
            }
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = cjk;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }

    // CI 的构建入口：先把中文字体铺好，再走原本的 Android 构建。
    public static class CiBuild
    {
        public static void Android()
        {
            LocalizationSetup.Apply();
            StereoBuilder.BuildAndroid();
        }
    }
}

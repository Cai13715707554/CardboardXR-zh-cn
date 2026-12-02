using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CardboardXR.UI
{
    // 运行时中英切换。界面文案以英文原文为键，词典给出中文；切换语言时扫描当前所有
    // TMP 文本，按原文/译文互查并替换，因此不用给每个标签挂组件，场景里烘焙好的
    // 文案（Core 的注视面板、应用库）和运行时代码新建的按钮都能一起切换。
    //  1) M3 创建的每个文本先用 M3.ButtonWidth 取中英文里较宽的那个宽度，换语言不截断。
    //  2) 中文由运行时生成的动态 TMP 字体资产渲染（Android 系统自带 Noto CJK），
    //     放进 TMP_Settings.fallbackFontAssets，Roboto 缺字时自动回退。
    //  3) 语言存在 PlayerPrefs，下次启动沿用；LocWatcher 每次进场后补扫新文本。
    public enum LocLang
    {
        English = 0,
        Chinese = 1
    }

    public static class Loc
    {
        const string k_PrefKey = "CardboardXR.Language";

        static bool s_Loaded;
        static LocLang s_Lang;
        static TMP_FontAsset s_Cjk;
        static bool s_FontTried;

        static readonly Dictionary<string, string> s_En2Zh = new Dictionary<string, string>
        {
            // 右上角设置按钮与它的下拉菜单
            { "Set viewer", "设置观看器" },
            { "Open settings", "打开设置" },
            { "Phone view", "手机单屏" },
            { "Viewer view", "观看器双眼" },
            { "Language", "语言" },
            { "Settings", "设置" },
            // 扫码换观看器
            { "Cancel", "取消" },
            { "Use Cardboard v1", "改用 Cardboard v1" },
            { "Point the camera at the QR code on your viewer.", "把相机对准观看器上的二维码。" },
            { "Reading viewer...", "正在读取观看器…" },
            { "Couldn't follow the code's link. Check the connection and try again.", "打不开二维码里的链接，请检查网络后重试。" },
            { "That doesn't look like a Cardboard viewer code. Trying again...", "这不像是 Cardboard 观看器的二维码，请再试一次…" },
            { "Viewer: Cardboard v1", "观看器：Cardboard v1" },
            // 大厅与提示
            { "Look around slowly, at the floor and any tables.", "慢慢环视四周，看看地板和桌面。" },
            { "Scanning your room", "正在扫描房间" },
            { "End Scan", "结束扫描" },
            { "Skip", "跳过" },
            { "Done", "完成" },
            { "Look at your palm, then pinch, for apps and settings", "看手掌再捏合，打开应用与设置" },
            { "Raise your hand into view to pinch", "把手抬进画面再捏合" },
            { "Look at an app to see what it is", "注视一个应用查看说明" },
            { "Next Apps", "下页应用" },
            { "Previous Apps", "上页应用" },
            // 视频
            { "Videos", "视频" },
            { "Play", "播放" },
            { "Pause", "暂停" },
            { "Next", "下一个" },
            { "Next page", "下一页" },
            { "Previous page", "上一页" },
            { "Next video", "下一个视频" },
            { "Back 10 s", "后退 10 秒" },
            { "Ahead 10 s", "前进 10 秒" },
            { "Refresh", "刷新" },
            { "Google Drive: pinch to download", "Google Drive：捏合下载" },
            { "No videos yet.", "还没有视频。" },
            // 绘画
            { "Brush", "画笔" },
            { "Reset", "重置" },
            { "Undo", "撤销" },
            { "Size", "大小" },
            { "Room", "房间" },
            // 传送门
            { "Move portal", "移动传送门" },
            // 击球
            { "Start", "开始" },
            { "Score", "得分" },
            { "New best!", "新纪录！" },
            { "Round over", "本局结束" },
            { "Perfect", "完美" },
            { "Get ready", "准备" },
            { "Open or pinch when asked", "按提示张开手掌或捏合" },
            { "PINCH thumb and index", "拇指与食指捏合" },
            { "OPEN your hand", "张开手掌" },
            { "Done. Thanks!", "完成，谢谢！" },
            // 注视面板工具栏
            { "Apps", "应用" },
            { "Recenter", "重新居中" },
            { "Passthrough", "透视" },
            { "6DoF", "6DoF" },
            { "3DoF", "3DoF" },
            // 应用库
            { "Orb Rush", "击球冲刺" },
            { "Paint in the air with your hand", "用手在空中作画" },
            { "Paint", "绘画" },
            { "Portal", "传送门" },
            { "Video", "视频" },
            { "Sandbox", "沙盒" },
            // 通用
            { "Close", "关闭" },
            { "Back", "返回" },
            { "Confirm", "确定" },
        };

        static readonly Dictionary<string, string> s_Zh2En = new Dictionary<string, string>();

        public static LocLang Current
        {
            get
            {
                if (!s_Loaded)
                {
                    s_Lang = (LocLang)PlayerPrefs.GetInt(k_PrefKey, (int)LocLang.English);
                    s_Loaded = true;
                    if (s_Lang == LocLang.Chinese)
                        EnsureCjkFont();
                }
                return s_Lang;
            }
        }

        public static bool IsChinese => Current == LocLang.Chinese;

        // 译成当前语言；没有词条就原样返回。
        public static string T(string english)
        {
            if (!IsChinese || string.IsNullOrEmpty(english))
                return english;
            return s_En2Zh.TryGetValue(english, out var zh) ? zh : english;
        }

        // 带参数的句子，如 Loc.T("Viewer: {0} {1}", vendor, model)。
        public static string T(string english, params object[] args)
        {
            var format = T(english);
            return args == null || args.Length == 0 ? format : string.Format(format, args);
        }

        // 测量用：不管当前是哪种语言，都给出中文写法，用来算按钮宽度。
        public static string ChineseOf(string english)
        {
            if (string.IsNullOrEmpty(english))
                return english;
            return s_En2Zh.TryGetValue(english, out var zh) ? zh : english;
        }

        public static void Toggle() => Set(IsChinese ? LocLang.English : LocLang.Chinese);

        public static void Set(LocLang lang)
        {
            s_Loaded = true;
            if (s_Lang == lang && PlayerPrefs.GetInt(k_PrefKey, -1) == (int)lang)
                return;
            s_Lang = lang;
            PlayerPrefs.SetInt(k_PrefKey, (int)lang);
            PlayerPrefs.Save();
            if (lang == LocLang.Chinese)
                EnsureCjkFont();
            Apply();
        }

        // 把当前所有 TMP 文本换成该语言的写法：中文找词典，英文按译文反查回原文。
        public static void Apply()
        {
            if (s_Zh2En.Count == 0)
            {
                foreach (var pair in s_En2Zh)
                    s_Zh2En[pair.Value] = pair.Key;
            }

            var chinese = IsChinese;
            foreach (var text in Resources.FindObjectsOfTypeAll<TMP_Text>())
            {
                if (text == null || !text.gameObject.scene.IsValid())
                    continue;
                var value = text.text;
                if (string.IsNullOrEmpty(value))
                    continue;
                if (chinese)
                {
                    if (s_En2Zh.TryGetValue(value, out var zh))
                        text.text = zh;
                }
                else if (s_Zh2En.TryGetValue(value, out var en))
                {
                    text.text = en;
                }
            }
        }

        // 中文靠运行时生成的动态字体渲染：系统字体里找得到中文字形，Roboto 缺字就回退到它。
        static void EnsureCjkFont()
        {
            if (s_Cjk != null || s_FontTried)
                return;
            s_FontTried = true;

            var os = Font.CreateDynamicFontFromOSFont(
                new[] { "Noto Sans CJK SC", "Noto Sans SC", "Source Han Sans SC", "Droid Sans Fallback", "sans-serif" }, 32);
            if (os == null)
            {
                Debug.LogWarning("[Loc] 系统里没找到带中文的字体，中文会显示成方框");
                return;
            }

            s_Cjk = TMP_FontAsset.CreateFontAsset(os);
            if (s_Cjk == null)
                return;
            s_Cjk.name = "Loc CJK Fallback";
            s_Cjk.atlasPopulationMode = AtlasPopulationMode.Dynamic;

            var fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks == null)
            {
                TMP_Settings.fallbackFontAssets = new List<TMP_FontAsset> { s_Cjk };
                return;
            }
            if (!fallbacks.Contains(s_Cjk))
                fallbacks.Add(s_Cjk);
        }

        // 应用启动后先把上次选的语言铺上去，并留一个看守者补扫之后新出现的文本。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!IsChinese)
                return;
            var watcher = new GameObject("Loc Watcher");
            Object.DontDestroyOnLoad(watcher);
            watcher.AddComponent<LocWatcher>();
            Apply();
        }
    }

    // 界面是运行时一帧帧建出来的，切换后新出现的文本由它按固定间隔补扫一次。
    public class LocWatcher : MonoBehaviour
    {
        float m_Next;

        void Update()
        {
            if (!Loc.IsChinese || Time.unscaledTime < m_Next)
                return;
            m_Next = Time.unscaledTime + 0.5f;
            Loc.Apply();
        }
    }
}

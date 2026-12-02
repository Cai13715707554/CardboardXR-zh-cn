using System;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // 把手机屏幕录成纹理，贴到前方一块面板上，由立体相机左右各渲染一次——
    // 于是它有了真实的深度和视差，而不是系统窗口硬贴在脸前那种"很凸"的平面。
    // 录屏走 MediaProjection（Android 14+ 由前台服务 MirrorService 持有），
    // 每帧把 RGBA 帧拷进 Texture2D，1280×720 大约 20–30 fps。
    public class ScreenMirrorView : MonoBehaviour
    {
        public const int Width = 1280;
        public const int Height = 720;
        // 面板放在前方多远、多大，单位米。
        const float k_Distance = 2f;
        const float k_Width = 1.6f;

        static ScreenMirrorView s_Instance;
        static AndroidJavaClass s_Plugin;

        Texture2D m_Texture;
        byte[] m_Frame;
        long m_Sequence = -1;
        Transform m_Head;

        public static bool IsShowing => s_Instance != null;

        public static bool Supported => Application.platform == RuntimePlatform.Android;

        // 开始镜像：先弹系统录屏授权，然后把纹理面板摆在头的正前方。
        public static void Show(Transform head)
        {
            if (!Supported)
                return;
            Attach();
            if (s_Instance == null)
            {
                var panel = new GameObject("Screen Mirror");
                s_Instance = panel.AddComponent<ScreenMirrorView>();
                s_Instance.Build(head);
            }
            s_Plugin.CallStatic("start", Width, Height);
        }

        public static void Hide()
        {
            if (s_Instance == null)
                return;
            s_Plugin?.CallStatic("stopService");
            Destroy(s_Instance.gameObject);
            s_Instance = null;
        }

        static void Attach()
        {
            if (s_Plugin != null)
                return;
            s_Plugin = new AndroidJavaClass("com.cardboardxr.screenmirror.ScreenMirror");
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            s_Plugin.CallStatic("attach", activity);
        }

        void Build(Transform head)
        {
            m_Head = head;
            m_Texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
            {
                // Android 的帧是自上而下的，Unity 纹理自下而上：把 UV 翻一下再采样。
                wrapMode = TextureWrapMode.Clamp,
            };
            m_Frame = new byte[Width * Height * 4];

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Mirror Surface";
            quad.transform.SetParent(transform, false);
            var shader = Shader.Find("Unlit/Texture");
            var material = new Material(shader);
            material.mainTexture = m_Texture;
            material.mainTextureScale = new Vector2(1f, -1f);
            material.mainTextureOffset = new Vector2(0f, 1f);
            quad.GetComponent<MeshRenderer>().material = material;

            Place();
        }

        // 面板立在头的正前方 k_Distance 米处，尺寸按 16:9 算。
        void Place()
        {
            if (m_Head == null)
                return;
            var forward = m_Head.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f)
                forward = Vector3.forward;
            forward.Normalize();

            var position = m_Head.position + forward * k_Distance;
            transform.position = position;
            transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            transform.Find("Mirror Surface").localScale = new Vector3(k_Width, k_Width * Height / (float)Width, 1f);
        }

        void Update()
        {
            if (s_Plugin == null)
                return;

            var sequence = s_Plugin.CallStatic<long>("sequence");
            if (sequence != m_Sequence)
            {
                if (s_Plugin.CallStatic<bool>("copyFrame", m_Frame))
                {
                    m_Sequence = sequence;
                    m_Texture.LoadRawTextureData(m_Frame);
                    m_Texture.Apply(false);
                }
            }

            // 面板固定在启动时的位置；戴上取景器后转头会看到它偏在一边，按 R 重新摆到正前方。
            if (Input.GetKeyDown(KeyCode.R))
                Place();
        }

        void OnDestroy()
        {
            if (m_Texture != null)
                Destroy(m_Texture);
        }
    }
}

using UnityEngine;
using Application = UnityEngine.Device.Application;
using Screen = UnityEngine.Device.Screen;

namespace Stokos.App
{
    /// <summary>
    /// Tells phones from tablets by Android's own rule: a tablet is at least 600 dp on its short side.
    /// Uses the UnityEngine.Device classes, so the editor's Device Simulator behaves like the device.
    /// </summary>
    public static class ScreenClass
    {
        public const float TabletMinDp = 600f;

        /// <summary>True on a phone; false on tablets, unfolded foldables, desktops and the plain Game view.</summary>
        public static bool IsPhone()
        {
            if (!Application.isMobilePlatform) return false;
            if (Application.platform == RuntimePlatform.IPhonePlayer)
                return !UnityEngine.Device.SystemInfo.deviceModel.StartsWith("iPad");
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var resources = activity.Call<AndroidJavaObject>("getResources"))
                using (var config = resources.Call<AndroidJavaObject>("getConfiguration"))
                {
                    int dp = config.Get<int>("smallestScreenWidthDp");
                    if (dp > 0) return dp < TabletMinDp;
                }
            }
            catch (AndroidJavaException e)
            {
                Debug.LogWarning("[Stokos] Screen size in dp not available: " + e.Message);
            }
#endif
            return IsPhoneSize(Screen.width, Screen.height, Screen.dpi);
        }

        /// <summary>The 600 dp rule from pixels and density; an unknown density counts as a phone.</summary>
        public static bool IsPhoneSize(int width, int height, float dpi) =>
            dpi <= 0f || Mathf.Min(width, height) * 160f / dpi < TabletMinDp;
    }
}

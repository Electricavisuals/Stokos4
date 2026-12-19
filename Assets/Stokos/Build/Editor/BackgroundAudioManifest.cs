using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace Stokos.Build.Editor
{
    /// <summary>
    /// Adds what "PLAY IN BACKGROUND" needs to the generated Android manifest: the foreground
    /// media-playback service (Assets/Plugins/Android/StokosAudioService.java), its permissions,
    /// a wake lock and the notification permission (Android 13+).
    /// </summary>
    public sealed class BackgroundAudioManifest : IPostGenerateGradleAndroidProject
    {
        const string AndroidNs = "http://schemas.android.com/apk/res/android";
        const string ServiceName = "cat.stokos.audio.StokosAudioService";

        static readonly string[] Permissions =
        {
            "android.permission.FOREGROUND_SERVICE",
            "android.permission.FOREGROUND_SERVICE_MEDIA_PLAYBACK",
            "android.permission.WAKE_LOCK",
            "android.permission.POST_NOTIFICATIONS",
        };

        public int callbackOrder => 10;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            var doc = new XmlDocument();
            doc.Load(manifestPath);
            var manifest = doc.DocumentElement;

            foreach (string permission in Permissions)
            {
                if (doc.SelectSingleNode($"/manifest/uses-permission[@*[local-name()='name']='{permission}']") != null) continue;
                var e = doc.CreateElement("uses-permission");
                e.SetAttribute("name", AndroidNs, permission);
                manifest.PrependChild(e);
            }

            var application = (XmlElement)doc.SelectSingleNode("/manifest/application");
            if (application == null)
            {
                application = doc.CreateElement("application");
                manifest.AppendChild(application);
            }
            if (application.SelectSingleNode($"service[@*[local-name()='name']='{ServiceName}']") == null)
            {
                var service = doc.CreateElement("service");
                service.SetAttribute("name", AndroidNs, ServiceName);
                service.SetAttribute("exported", AndroidNs, "false");
                service.SetAttribute("foregroundServiceType", AndroidNs, "mediaPlayback");
                application.AppendChild(service);
            }
            doc.Save(manifestPath);
        }
    }
}

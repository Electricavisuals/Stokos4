using System;
using System.Runtime.InteropServices;
using System.Threading;
using Stokos.Core;
using UnityEngine;
using UnityEngine.Android;

namespace Stokos.Audio
{
    /// <summary>
    /// "PLAY IN BACKGROUND": keeps the engine sounding with the screen off or in another app.
    /// Desktop: Unity's runInBackground. Android, where Unity pauses its audio in the background:
    /// a foreground media service (Java, Assets/Plugins/Android) keeps the process awake, and a
    /// thread of ours renders the engine into an AudioTrack while the Unity output stays silent.
    /// Only works on a device (the editor just sets runInBackground).
    /// </summary>
    public sealed class BackgroundAudio : IDisposable
    {
        const int Frames = 512;
        const string ServiceClass = "cat.stokos.audio.StokosAudioService";
        const string TrackClass = "cat.stokos.audio.StokosAudioTrack";
        const string NotificationPermission = "android.permission.POST_NOTIFICATIONS";

        readonly StokosEngine _engine;
        readonly StokosAudioOutput _output;
        readonly int _sampleRate;
        Thread _thread;
        volatile bool _running;
        AndroidJavaObject _track;

        public BackgroundAudio(StokosEngine engine, StokosAudioOutput output, int sampleRate)
        {
            _engine = engine;
            _output = output;
            _sampleRate = sampleRate;
        }

        public bool Enabled { get; private set; }

        static bool OnAndroidDevice => Application.platform == RuntimePlatform.Android;

        public void SetEnabled(bool on)
        {
            Application.runInBackground = on;
            if (on == Enabled) return;
            Enabled = on;
            if (!OnAndroidDevice) return;
            if (on) StartAndroid();
            else StopAndroid();
        }

        void StartAndroid()
        {
            try
            {
                if (!Permission.HasUserAuthorizedPermission(NotificationPermission))
                    Permission.RequestUserPermission(NotificationPermission);
                using (var service = new AndroidJavaClass(ServiceClass))
                    service.CallStatic("start", AndroidApplication.currentActivity);

                _track = new AndroidJavaObject(TrackClass, _sampleRate, Frames);
                IntPtr address;
                using (var buffer = _track.Call<AndroidJavaObject>("buffer"))
                    unsafe { address = (IntPtr)AndroidJNI.GetDirectBufferAddress(buffer.GetRawObject()); }
                IntPtr write = AndroidJNI.GetMethodID(_track.GetRawClass(), "write", "(I)I");
                IntPtr track = _track.GetRawObject();

                _output.Bypass = true;
                _running = true;
                _thread = new Thread(() => Render(track, write, address)) { IsBackground = true, Name = "Stokos background audio" };
                _thread.Priority = System.Threading.ThreadPriority.Highest;
                _thread.Start();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Stokos: background audio not available: " + e.Message);
                StopAndroid();
            }
        }

        void Render(IntPtr track, IntPtr write, IntPtr address)
        {
            AndroidJNI.AttachCurrentThread();
            var samples = new float[Frames * 2];
            var args = new jvalue[1];
            args[0].i = samples.Length * sizeof(float);
            try
            {
                while (_running)
                {
                    lock (_engine) _engine.Process(samples, 2);
                    Marshal.Copy(samples, 0, address, samples.Length);
                    if (AndroidJNI.CallIntMethod(track, write, args) < 0) Thread.Sleep(20);
                }
            }
            finally
            {
                AndroidJNI.DetachCurrentThread();
            }
        }

        void StopAndroid()
        {
            _running = false;
            _thread?.Join(500);
            _thread = null;
            try
            {
                _track?.Call("release");
                _track?.Dispose();
                using (var service = new AndroidJavaClass(ServiceClass))
                    service.CallStatic("stop", AndroidApplication.currentActivity);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Stokos: stopping background audio: " + e.Message);
            }
            _track = null;
            _output.Bypass = false;
        }

        public void Dispose()
        {
            if (Enabled && OnAndroidDevice) StopAndroid();
            Enabled = false;
        }
    }
}

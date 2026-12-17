using Stokos.Core;
using UnityEngine;

namespace Stokos.Audio
{
    /// <summary>
    /// Thin bridge from Unity's audio thread to the pure C# <see cref="StokosEngine"/>.
    /// Needs a playing AudioSource without clip on the same GameObject; the engine overwrites
    /// the buffer in <see cref="OnAudioFilterRead"/>. No allocations on the audio thread.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class StokosAudioOutput : MonoBehaviour
    {
        StokosEngine _engine;
        AudioSource _source;

        /// <summary>The engine being played (assign before or after enabling).</summary>
        public StokosEngine Engine
        {
            get => _engine;
            set => _engine = value;
        }

        void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = true;
            _source.spatialBlend = 0f;
            _source.volume = 1f;
        }

        void OnEnable()
        {
            if (!_source.isPlaying) _source.Play();
        }

        void OnDisable()
        {
            if (_source != null) _source.Stop();
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            var engine = _engine;
            if (engine == null)
            {
                System.Array.Clear(data, 0, data.Length);
                return;
            }
            engine.Process(data, channels);
        }
    }
}

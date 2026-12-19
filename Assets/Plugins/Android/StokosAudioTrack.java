package cat.stokos.audio;

import android.media.AudioAttributes;
import android.media.AudioFormat;
import android.media.AudioTrack;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;

/**
 * Stereo float AudioTrack fed by the C# engine through a direct buffer: C# writes the samples
 * at the buffer's address, then calls write(bytes) from its own thread. Unity pauses its audio
 * when the app goes to the background; this track does not.
 */
public final class StokosAudioTrack {
    private final int sampleRate;
    private final ByteBuffer buffer;
    private AudioTrack track;

    public StokosAudioTrack(int sampleRate, int frames) {
        this.sampleRate = sampleRate;
        buffer = ByteBuffer.allocateDirect(frames * 2 * 4).order(ByteOrder.nativeOrder());
        track = build();
    }

    /** The shared buffer (frames × 2 channels × float). */
    public ByteBuffer buffer() {
        return buffer;
    }

    /** Plays the first bytes of the buffer; blocks until they fit. Rebuilds a dead track. */
    public int write(int bytes) {
        buffer.clear();
        int written = track.write(buffer, bytes, AudioTrack.WRITE_BLOCKING);
        if (written < 0) {
            track.release();
            track = build();
        }
        return written;
    }

    public void release() {
        track.pause();
        track.flush();
        track.release();
    }

    private AudioTrack build() {
        int mask = AudioFormat.CHANNEL_OUT_STEREO;
        int min = AudioTrack.getMinBufferSize(sampleRate, mask, AudioFormat.ENCODING_PCM_FLOAT);
        AudioTrack t = new AudioTrack.Builder()
            .setAudioAttributes(new AudioAttributes.Builder()
                .setUsage(AudioAttributes.USAGE_MEDIA)
                .setContentType(AudioAttributes.CONTENT_TYPE_MUSIC)
                .build())
            .setAudioFormat(new AudioFormat.Builder()
                .setEncoding(AudioFormat.ENCODING_PCM_FLOAT)
                .setSampleRate(sampleRate)
                .setChannelMask(mask)
                .build())
            .setBufferSizeInBytes(Math.max(min, buffer.capacity()) * 2)
            .setTransferMode(AudioTrack.MODE_STREAM)
            .build();
        t.play();
        return t;
    }
}

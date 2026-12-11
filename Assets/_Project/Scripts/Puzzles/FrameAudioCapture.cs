using System;
using System.IO;
using System.Text;
using Unity.Collections;
using UnityEngine;

namespace NullSpace.Puzzles
{
    // Render the listener mix once per captured game frame, including frames spent in a pause menu.
    internal sealed class FrameAudioCapture : IDisposable
    {
        readonly BinaryWriter file;
        readonly int channels;
        NativeArray<float> buffer;
        byte[] pcm;

        internal FrameAudioCapture(string path)
        {
            var mode = AudioSettings.speakerMode;
            channels = mode switch {
                AudioSpeakerMode.Mono => 1, AudioSpeakerMode.Stereo or AudioSpeakerMode.Prologic => 2,
                AudioSpeakerMode.Quad => 4, AudioSpeakerMode.Surround => 5,
                AudioSpeakerMode.Mode5point1 => 6, AudioSpeakerMode.Mode7point1 => 8,
                _ => throw new NotSupportedException("Unsupported capture layout: " + mode)
            };
            file = new BinaryWriter(File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read));
            try
            {
                int rate = AudioSettings.outputSampleRate;
                file.Write(Encoding.ASCII.GetBytes("RIFF")); file.Write(0);
                file.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); file.Write(16);
                file.Write((short)1); file.Write((short)channels); file.Write(rate);
                file.Write(rate * channels * 2); file.Write((short)(channels * 2)); file.Write((short)16);
                file.Write(Encoding.ASCII.GetBytes("data")); file.Write(0);
                if (!AudioRenderer.Start()) throw new InvalidOperationException("Unity could not start audio capture");
            }
            catch { file.Dispose(); throw; }
        }

        internal void WriteFrame()
        {
            int samples = AudioRenderer.GetSampleCountForCaptureFrame() * channels;
            if (samples == 0) return;
            if (!buffer.IsCreated || buffer.Length != samples)
            {
                if (buffer.IsCreated) buffer.Dispose();
                buffer = new NativeArray<float>(samples, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                pcm = new byte[samples * 2];
            }
            if (!AudioRenderer.Render(buffer)) throw new IOException("Unity could not render the captured audio frame");
            for (int i = 0; i < samples; i++)
            {
                short value = (short)Mathf.RoundToInt(Mathf.Clamp(buffer[i], -1f, 1f) * 32767f);
                pcm[2*i] = (byte)value;
                pcm[2*i+1] = (byte)(value >> 8);
            }
            file.Write(pcm);
        }

        public void Dispose()
        {
            AudioRenderer.Stop();
            if (buffer.IsCreated) buffer.Dispose();
            long length = file.BaseStream.Length;
            file.BaseStream.Position = 4;
            file.Write(checked((uint)(length - 8)));
            file.BaseStream.Position = 40;
            file.Write(checked((uint)(length - 44)));
            file.Dispose();
        }
    }
}

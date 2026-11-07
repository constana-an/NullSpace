namespace NullSpace.Audio
{
    /// <summary>
    /// Seamless loop buffers for the synthesised loops (S8C §2/§4). Synthesise <c>loopSamples + crossfade</c>
    /// samples, then call <see cref="Trim"/>: the extra tail is crossfaded into the head and dropped, so the last
    /// output sample is followed — across the loop point — by the sample that originally followed it, faded into the
    /// head. No sample ever jumps back (the old "copy the head into the tail" step did).
    /// </summary>
    internal static class SynthLoop
    {
        /// <summary>Returns <paramref name="data"/>.Length − <paramref name="crossfade"/> samples that loop seamlessly.</summary>
        internal static float[] Trim(float[] data, int crossfade)
        {
            int length = data.Length - crossfade;
            var loop = new float[length];
            for (int i = 0; i < length; i++)
            {
                if (i < crossfade)
                {
                    // Equal-gain linear crossfade: the overflow tail (continuation of the end) fades into the head.
                    float w = i / (float)crossfade;
                    loop[i] = data[i] * w + data[length + i] * (1f - w);
                }
                else
                {
                    loop[i] = data[i];
                }
            }
            return loop;
        }
    }
}

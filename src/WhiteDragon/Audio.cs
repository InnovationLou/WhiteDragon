using System;
using System.IO;
using System.Media;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace WhiteDragon;

// Sound effects are local PCM16 samples. Rebuild the four tiny streams only on
// a volume change; never edit the system mixer or accept executable add-ons.
internal sealed class Audio : IDisposable
{
    private readonly Dictionary<string, SoundPlayer> players = new();
    private SoundPlayer? playing;
    private int lastVolume = -1;

    public void Play(string id, int volume)
    {
        if (volume <= 0)
            return;
        try
        {
            if (lastVolume != volume)
            {
                Dispose();
                lastVolume = volume;
            }
            if (!players.TryGetValue(id, out var player))
            {
                using var input = typeof(Audio).Assembly.GetManifestResourceStream("Sound." + id);
                if (input == null)
                    return;
                using var stream = new MemoryStream();
                input.CopyTo(stream);
                byte[] data = stream.ToArray();
                // All four resources use the canonical 44-byte RIFF PCM header.
                for (int n = 44; n + 1 < data.Length; n += 2)
                {
                    var sample = data.AsSpan(n, 2);
                    var v = BinaryPrimitives.ReadInt16LittleEndian(sample);
                    BinaryPrimitives.WriteInt16LittleEndian(sample, (short)(v * volume / 100));
                }
                player = new SoundPlayer(new MemoryStream(data, false));
                player.Load();
                players.Add(id, player);
            }
            player.Play();
            playing = player;
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or IOException) { }
    }
    public void Stop()
    {
        playing?.Stop();
        playing = null;
    }
    public void Dispose()
    {
        Stop();
        foreach (var p in players.Values)
        {
            var stream = p.Stream;
            p.Dispose();
            stream?.Dispose();
        }
        players.Clear();
    }
}

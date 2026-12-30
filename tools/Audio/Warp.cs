namespace Audio;

/// <summary>
/// The music of the third world: wide, cold and fast, circling a black hole. The arpeggio counts in fives and threes
/// against the beat, so it never sits still. Every part ends by falling in. The last chorus brings back the theme of the
/// first world as the finale of the game.
/// </summary>
static class Warp
{
    private const string Harmony = """
        D2 F3 A3 C4 E4 | D2 G3 A3 C4 E4 | Bb1 F3 A3 C4 D4 | Bb1 F3 A3 D4 F4 | G1 F3 Bb3 D4 A4 | A1 E3 G3 C4 D4 | Bb1 F3 A3 C4 D4 | A1 E3 G3 A3 D4 |
        Bb1 F3 A3 C4 D4 | C2 E3 G3 D4 E4 | D2 F3 A3 C4 E4 | F1 A3 C4 F4 G4 | G1 Bb3 D4 F4 A4 | A1 G3 C4 E4 G4 | Bb1 F3 A3 D4 F4 | A1 E3 G3 C#4 E4
        """;

    private const string Drift = """
        A4:6 .:2 C5:4 D5:4 | E5:10 D5:6 | F5:8 C5:4 D5:4 | C5:6 D5:2 A4:8 |
        Bb4:6 D5:2 F5:4 A5:4 | G5:8 E5:8 | F5:6 G5:2 D5:4 C5:4 | D5:8 E5:8
        """;
    private const string Soar = """
        F5:12 D5:4 | G5:12 E5:4 | A5:16 | C6:10 A5:6 |
        Bb5:12 A5:4 | C6:8 E6:8 | D6:12 C6:4 | C#6:8 E6:8
        """;
    private const string Under = """
        D5:12 Bb4:4 | E5:12 C5:4 | F5:16 | A5:10 F5:6 |
        D5:12 F5:4 | E5:8 G5:8 | F5:12 A5:4 | A5:8 C#6:8
        """;

    // The theme of the first world, a fourth higher. Some notes bend to the new chords.
    private const string Theme = """
        D5:3 F5:3 A5:6 G5:2 F5:2 | E5:3 C5:3 E5:4 A5:4 G5:2 | A5:6 G5:2 F5:2 G5:2 A5:4 | G5:6 E5:2 C5:4 E5:2 G5:2 |
        D5:3 F5:3 A5:6 C6:2 A5:2 | E6:6 D6:2 C6:4 A5:2 C6:2 | Bb5:3 A5:3 G5:4 Bb5:2 D6:4 | C#6:6 E6:2 A5:8
        """;
    private const string ThemeBelow = """
        Bb4:3 D5:3 F5:6 D5:2 D5:2 | C5:3 G4:3 C5:4 E5:4 D5:2 | F5:6 E5:2 D5:2 E5:2 F5:4 | C5:6 C5:2 A4:4 C5:2 C5:2 |
        Bb4:3 D5:3 F5:6 G5:2 F5:2 | C6:6 A5:2 G5:4 E5:2 G5:2 | F5:3 F5:3 D5:4 F5:2 Bb5:4 | A5:6 C#6:2 E5:8
        """;
    private const string Hint = """
        A5:3 C6:3 E6:10 | .:16 | D6:3 C6:3 A5:10 | .:16 | D6:3 F6:3 A6:10 | .:8 G6:4 E6:4 | D6:3 C6:3 F5:10 | .:16
        """;

    public static Score Compose()
    {
        var score = new Score("world3", 3582, Harmony, sections: 6);
        Clip drums = null!, bass = null!, melody = null!, peak = null!;
        Parallel.Invoke(() => drums = Drum(score), () => bass = Bass(score), () => melody = Melody(score), () => peak = Peak(score));

        //                              circling  first   drift  chorus  falling finale
        score.Layer("drums", drums, calm: [0.0, 0.0, 0.0, 0.0, 0.0, 0.0], full: [0.8, 0.88, 0.85, 1.0, 0.25, 1.0]);
        score.Layer("bass", bass, calm: [0.65, 0.7, 0.7, 0.7, 0.55, 0.7], full: [0.85, 0.9, 0.88, 0.97, 0.7, 1.0]);
        score.Layer("melody", melody, calm: [0.8, 0.75, 0.75, 0.7, 0.8, 0.7], full: [0.95, 0.95, 0.95, 1.0, 0.95, 1.0]);
        score.Layer("peak", peak, calm: [0.0, 0.0, 0.0, 0.0, 0.0, 0.0], full: [0.5, 0.7, 0.55, 0.9, 0.55, 1.0]);
        return score;
    }

    /// <summary>A broken beat in the first half and a straight one that runs in the second.</summary>
    private static Clip Drum(Score s)
    {
        Clip kick = Drums.Kick(33, 0.32, 1.3, 2.1), snare = Drums.Snare(57, 0.4, 0.16, 12), clap = Drums.Clap(13), tick = Drums.Metal(0.028, 8200, 0.6, 14);
        Clip open = Drums.Metal(0.2, 7000, 0.55, 15), ride = Drums.Metal(0.5, 5600, 0.8, 16), crash = Drums.Metal(2, 4600, 0.35, 17);
        Clip low = s.Empty(16), high = s.Empty(16);
        s.Beat(low, kick, "x.....x...x.....x..x..x...x...o.", 0, 8);
        s.Beat(low, kick, "x...x...x...x...x...x...x..ox...", 8, 8);
        s.Beat(low, snare, "....x.......x...", 0, 8, 0.52);
        s.Beat(low, snare, "....x.......x...", 8, 8, 0.85); // has to get through the kick here
        s.Beat(high, clap, "....x.......x...", 8, 8, 0.6);
        s.Beat(high, snare, ".......-.-.....-", 0, 15, 0.3, -0.1);
        // Accents in threes over the bar line, like the arpeggio.
        s.Beat(high, tick, "x-ox-ox-ox-ox-ox-ox-ox-ox-ox-ox-ox-ox-ox-ox-ox-o", 0, 16, 0.36, 0.3);
        s.Beat(high, open, "..........x.......x.......x.....", 0, 8, 0.24, -0.3);
        s.Beat(high, open, "..x...x...x...x.", 8, 8, 0.3, -0.15);
        s.Beat(high, ride, "x...o.x.o...x.o.", 8, 8, 0.15, 0.45);
        high.Place(crash, 0, 0.3, -0.25).Place(crash, 8 * s.Bar, 0.42, 0.25).Place(crash, 12 * s.Bar, 0.2, -0.25);

        // Toms in groups of three that fall from right to left.
        int[] fall = [60, 57, 53, 55, 52, 48, 50, 46, 43, 45, 41, 38];
        for (int i = 0; i < 6; i++) low.Place(Drums.Tom(fall[i * 2]), 7 * s.Bar + (10 + i) * s.Step, 0.42, 0.7 - i * 0.25);
        for (int i = 0; i < 12; i++) low.Place(Drums.Tom(fall[i]), 15 * s.Bar + (4 + i) * s.Step, 0.45, 0.8 - i * 0.14);
        for (int i = 0; i < 4; i++) high.Place(snare, 15 * s.Bar + (12 + i) * s.Step, 0.2 + 0.1 * i);
        return low.Place(high, 0).Through(new Compressor(-14, 3, 0.01, 0.1, 2)).Drive(1.5).Loud(-16);
    }

    private static Clip Bass(Score s)
    {
        // Three copies that beat against each other growl without any extra effect.
        var growl = new Patch(Voices: 3, Detune: 14, Spread: 0.25, Pulse: 0.4, Width: 0.4, Sub: 1.1, Below: 0, Cutoff: 330, Resonance: 1.5, Sweep: 2.6, FilterDecay: 0.24, Track: 0.4, Decay: 0.3, Hold: 0.7, Release: 0.04, Drive: 1.9);
        var voice = new Patch(Voices: 7, Detune: 15, Spread: 1, Saw: 0.7, Pulse: 0.4, Width: 0.3, Attack: 0.3, Hold: 0.95, Release: 0.9, Cutoff: 5000, Track: 0);
        Clip bass = s.Empty(16), choir = s.Empty(16);
        for (int bar = 0; bar < 16; bar++)
        {
            int[] chord = s.Chord(bar);
            string line = bar < 8 ? "x..x..x..x..x.8." : ".xox.xox.xox.x8x";
            for (int i = 0; i < 16; i++)
            {
                if (line[i] == '.') continue;
                double length = bar < 8 ? 1.9 : 0.85;
                Synth.Play(bass, growl, bar * s.Bar + i * s.Step, length * s.Step, chord[0] + (line[i] == '8' ? 12 : 0), line[i] == 'o' ? 0.8 : 1);
            }
            foreach (int key in chord[1..]) Synth.Play(choir, voice, bar * s.Bar, 15.6 * s.Step, key, 0.5);
        }
        s.Pump(bass, 0.5, 0.5).Loud(-18);
        // The mouth opens slowly and closes again every eight bars.
        choir = Sung(choir, t => 0.5 - 0.5 * Math.Cos(Math.Tau * t * Dsp.Rate / (8 * s.Bar)));
        choir.Through(new Chorus(0.4)).Through(new Reverb(3.6, 1, 5500, 0.03), 0.5, 0.8).Through(Eq.LowCut(200));
        s.Pump(choir, 0.6, 0.85).Loud(-24.5);
        return bass.Place(choir, 0);
    }

    private static Clip Melody(Score s)
    {
        var glass = new Patch(Voices: 2, Detune: 6, Spread: 0.6, Saw: 0.6, Pulse: 0.7, Width: 0.22, Decay: 0.16, Hold: 0.08, Release: 0.1, Cutoff: 620, Resonance: 2.2, Sweep: 3, FilterDecay: 0.13, Track: 0.5);
        var lead = new Patch(Voices: 5, Detune: 11, Spread: 0.55, Pulse: 0.35, Attack: 0.03, Decay: 0.8, Hold: 0.85, Release: 0.35, Cutoff: 2600, Resonance: 0.85, Sweep: 0.9, FilterAttack: 0.06, FilterDecay: 0.7, FilterHold: 0.5, Vibrato: 20, Glide: 0.12);
        var herald = lead with { Voices = 3, Detune = 9, Attack = 0.01, Decay = 0.5, Hold = 0.75, Release = 0.2, Cutoff = 3000, Vibrato = 14, Glide = 0.045 };
        var second = lead with { Voices = 7, Detune = 18, Spread = 1, Cutoff = 1900, Vibrato = 10 };
        var hollow = new Patch(Voices: 2, Detune: 5, Spread: 0.3, Saw: 0, Pulse: 1, Width: 0.5, Attack: 0.04, Hold: 0.9, Release: 0.3, Cutoff: 1300, Sweep: 0.6, FilterHold: 0.5, Vibrato: 24, Glide: 0.16);
        var wall = new Patch(Voices: 9, Detune: 20, Spread: 1, Pulse: 0.2, Attack: 0.01, Decay: 0.5, Hold: 0.6, Release: 0.3, Cutoff: 1100, Sweep: 1.8, FilterAttack: 0.03, FilterDecay: 0.6, FilterHold: 0.4);
        Clip arp = s.Empty(48), song = s.Empty(48), back = s.Empty(48), bells = s.Empty(48), space = s.Empty(48);

        // Five notes over sixteenths come back to the beat only after five beats. A second line in the other ear counts in threes.
        int[] five = [1, 3, 2, 4, 3], three = [4, 2, 3];
        for (int bar = 0; bar < 48; bar++)
        {
            int[] chord = s.Chord(bar);
            int section = bar / 8;
            double open = section switch { 0 => 0.55 + bar * 0.09, 2 => 0.9, 4 => 1.1 - (bar - 32) * 0.08, _ => 1.3 };
            for (int i = 0; i < 16; i++)
            {
                int count = bar % 4 * 16 + i;
                if (section != 4 || i % 2 == 0)
                    Synth.Play(arp, glass, bar * s.Bar + i * s.Step, 0.75 * s.Step, chord[five[count % 5]] + (count % 5 == 3 ? 24 : 12), count % 5 == 0 ? 1 : 0.6, -0.45, open: open);
                if (section is 1 or 3 or 5 && count % 3 != 1)
                    Synth.Play(arp, glass, bar * s.Bar + i * s.Step, 0.6 * s.Step, chord[three[count % 3]] + 24, (count % 3 == 0 ? 0.6 : 0.35) * (section == 5 ? 0.6 : 1), 0.6, open: open);
            }
        }

        s.Sing(song, hollow, Soar, 8, 0.6, transpose: -12);
        s.Sing(song, hollow, Drift, 16, 0.62);
        s.Sing(song, lead, Soar, 24);
        s.Sing(back, second, Under, 24, 0.75);
        s.Sing(song, herald, Theme, 40);
        s.Sing(song, herald, Theme, 40, 0.65, transpose: -12);
        s.Sing(back, second, ThemeBelow, 40, 0.6);
        foreach (int start in new[] { 0, 32 })
            foreach (Note note in Score.Melody(Hint))
                Synth.Bell(bells, start * s.Bar + note.Start * s.Step, note.Key, start == 0 ? 0.6 : 0.8, note.Start % 32 < 6 ? -0.4 : 0.3, 2.2, 3.01, 1.8, 0.6);
        // A cold sparkle over the chorus and the finale.
        for (int bar = 24; bar < 48; bar++)
        {
            if (bar is >= 32 and < 40) continue;
            int[] chord = s.Chord(bar);
            for (int i = 0; i < 16; i += 3) Synth.Bell(bells, bar * s.Bar + i * s.Step, chord[1 + i / 3 % 4] + 24, 0.32, i % 2 == 0 ? 0.6 : -0.6, 0.7, 7.02, 1.2, 0.15);
        }
        foreach (int bar in Enumerable.Range(0, 48).Where(b => b is >= 24 and < 32 or >= 40))
            foreach (int hit in new[] { 0, 6, 10 })
                foreach (int key in s.Chord(bar)[1..]) Synth.Play(back, wall, bar * s.Bar + hit * s.Step, (hit == 10 ? 5 : 3.5) * s.Step, key + (bar < 32 ? 12 : 0), 0.3);

        // Half speed while everything falls: one deep hit and one distant crack per bar.
        Clip deep = Drums.Impact(33, 1.6), crack = Drums.Snare(50, 0.9, 0.5, 18).Through(Eq.HighCut(3800));
        for (int bar = 32; bar < 40; bar++) space.Place(deep, bar * s.Bar, bar % 4 == 0 ? 0.55 : 0.4).Place(crack, bar * s.Bar + 8 * s.Step, 0.3);
        // Each part ends by falling in, and a chord played backwards pulls the next one out.
        for (int next = 8; next <= 48; next += 8)
        {
            bool deepest = next is 32 or 40; // before the half speed and before the finale
            int bars = deepest ? 2 : 1;
            space.Place(Fall(bars * s.Bar / Dsp.Rate, s.Chord(next - 1)[^1] + (deepest ? 24 : 12)), (next - bars) * s.Bar, deepest ? 0.5 : 0.2);
            Clip swell = Backwards(s, next % 48);
            space.Place(swell, next * s.Bar - swell.Length, deepest ? 0.55 : 0.4);
        }

        arp.Through(new PingPong(3 * s.Step, 0.5, 4500), 0.42, 1);
        s.Pump(arp, 0.4, 0.6).Loud(-24);
        song.Through(new PingPong(6 * s.Step, 0.4, 3200), 0.3, 1).Through(new Reverb(3, 1, 5500, 0.04), 0.32, 1).Loud(-18.2);
        back.Through(new Chorus(0.45)).Through(new Reverb(2.8, 1, 5500, 0.03), 0.3, 0.9);
        s.Pump(back, 0.45, 0.65).Loud(-23);
        bells.Through(new PingPong(5 * s.Step, 0.5, 6000), 0.4, 1).Through(new Reverb(4, 1, 8000, 0.03), 0.55, 0.85).Loud(-25);
        space.Through(new Reverb(3, 1, 5000, 0.02), 0.35, 0.9).Loud(-25);
        return arp.Place(song, 0).Place(back, 0).Place(bells, 0).Place(space, 0);
    }

    /// <summary>Comes in with nitro and speed: stabs in groups of three, a racing line on top and a bass that bites.</summary>
    private static Clip Peak(Score s)
    {
        var stab = new Patch(Voices: 9, Detune: 26, Spread: 1, High: 0.5, Attack: 0.003, Decay: 0.18, Hold: 0.6, Release: 0.07, Cutoff: 4600, Resonance: 0.8, Sweep: 0.6, FilterDecay: 0.15, Track: 0.2);
        var race = new Patch(Voices: 3, Detune: 9, Spread: 1, Saw: 0.8, Pulse: 0.6, Width: 0.2, Decay: 0.09, Hold: 0, Release: 0.05, Cutoff: 2600, Resonance: 1.6, Sweep: 1.6, FilterDecay: 0.08);
        var bite = new Patch(Voices: 3, Detune: 16, Spread: 0.8, Pulse: 0.5, Decay: 0.12, Hold: 0.3, Release: 0.04, Cutoff: 900, Resonance: 1.8, Sweep: 2, FilterDecay: 0.1, Drive: 2.4);
        Clip stabs = s.Empty(16), racing = s.Empty(16), biting = s.Empty(16), top = s.Empty(16);
        for (int bar = 0; bar < 16; bar++)
        {
            int[] chord = s.Chord(bar);
            for (int i = 0; i < 16; i++)
            {
                bool hit = bar < 8 ? i is 0 or 3 or 6 or 9 or 12 or 14 : i is 0 or 2 or 3 or 5 or 6 or 8 or 10 or 11 or 13 or 14;
                if (hit) foreach (int key in chord[1..]) Synth.Play(stabs, stab, bar * s.Bar + i * s.Step, (bar < 8 ? 1.6 : 0.75) * s.Step, key + 12, i % 8 == 0 ? 0.5 : 0.38);
                int count = bar % 2 * 16 + i;
                Synth.Play(racing, race, bar * s.Bar + i * s.Step, 0.6 * s.Step, chord[1 + count * 3 % 4] + (count % 3 == 0 ? 36 : 24), count % 3 == 0 ? 0.95 : 0.6, count % 2 == 0 ? 0.75 : -0.75);
                if (i % 4 != 0) Synth.Play(biting, bite, bar * s.Bar + i * s.Step, 0.7 * s.Step, chord[0] + 12, i % 4 == 2 ? 1 : 0.7);
            }
        }
        Clip shaker = Drums.Metal(0.025, 9500, 0.15, 19);
        s.Beat(top, shaker, "xoox", 0, 16, 0.3, -0.3);
        top.Place(Drums.Reverse(1.7), 8 * s.Bar - 1.7 * Dsp.Rate, 0.4).Place(Drums.Reverse(1.7), 16 * s.Bar - 1.7 * Dsp.Rate, 0.4);
        stabs.Through(new Reverb(1.8, 0.9, 6500, 0.02), 0.25, 1).Through(Eq.LowCut(320));
        s.Pump(stabs, 0.7, 0.8).Loud(-23);
        racing.Through(new PingPong(3 * s.Step, 0.45, 6500), 0.4, 1).Loud(-27);
        biting.Through(Eq.LowCut(150)).Loud(-28);
        return stabs.Place(racing, 0).Place(biting, 0).Place(top.Loud(-30), 0);
    }

    /// <summary>Turns a synthesizer into a choir: a mouth is a set of narrow filters, and their pitches make the vowel.</summary>
    /// <param name="open">Over time in seconds: 0 is an "oo" and 1 an "ah".</param>
    private static Clip Sung(Clip clip, Func<double, double> open)
    {
        (double Closed, double Open, double Gain, double Narrow)[] mouth = [(330, 750, 1, 5), (800, 1180, 0.7, 7), (2300, 2700, 0.35, 9), (3300, 3700, 0.25, 10), (4600, 5000, 0.12, 9)];
        var sung = new Clip(clip.Length, clip.Loops);
        Parallel.For(0, 2, side =>
        {
            float[] from = side == 0 ? clip.Left : clip.Right, to = side == 0 ? sung.Left : sung.Right;
            var filters = new Filter[mouth.Length];
            for (int i = -Dsp.Rate; i < from.Length; i++) // starts a second early, to know what rings over from the end
            {
                int at = (i + from.Length) % from.Length;
                if (at % 64 == 0 || i == -Dsp.Rate)
                {
                    double now = open((double)at / Dsp.Rate);
                    for (int k = 0; k < mouth.Length; k++) filters[k].Tune(mouth[k].Closed + (mouth[k].Open - mouth[k].Closed) * now, mouth[k].Narrow);
                }
                double value = 0.08 * from[at];
                for (int k = 0; k < mouth.Length; k++) value += mouth[k].Gain * filters[k].Band(from[at]);
                if (i >= 0) to[i] = (float)value;
            }
        });
        return sung;
    }

    /// <summary>A tone that sinks faster and faster and gets darker, like light near a black hole.</summary>
    private static Clip Fall(double seconds, double note)
    {
        var random = new Random(20);
        Clip clip = Clip.Seconds(seconds);
        for (int side = 0; side < 2; side++)
        {
            Osc first = new(random.NextDouble()), second = new(random.NextDouble());
            Filter low = default, air = default;
            float[] to = side == 0 ? clip.Left : clip.Right;
            for (int i = 0; i < to.Length; i++)
            {
                double x = (double)i / to.Length, pitch = Dsp.Pitch(note - 40 * x * x) / Dsp.Rate;
                if (i % 16 == 0)
                {
                    low.Tune(5200 * Math.Pow(0.04, x), 1.4);
                    air.Tune(7000 * Math.Pow(0.03, x), 1.8);
                }
                double tone = first.Saw(pitch * (side == 0 ? 1.004 : 0.997)) + second.Saw(pitch * (side == 0 ? 0.995 : 1.006));
                to[i] = (float)((0.5 * low.Low(tone) + 0.5 * air.Band(random.NextDouble() * 2 - 1)) * Dsp.Smooth(x * 3) * Dsp.Smooth((1 - x) * 8));
            }
        }
        return clip.ToPeak(0.8);
    }

    /// <summary>The chord of a bar with its echo in a large room, played backwards.</summary>
    private static Clip Backwards(Score s, int bar)
    {
        Clip clip = new((int)s.Bar, false);
        foreach (int key in s.Chord(bar)[1..]) Synth.Bell(clip, 0, key + 12, 0.5, 0, 1.4);
        clip.Through(new Reverb(2.6, 1, 7000, 0.001), 0.8, 0.4).Shape(t => Math.Min(1, (clip.Length / (double)Dsp.Rate - t) * 4));
        Array.Reverse(clip.Left);
        Array.Reverse(clip.Right);
        return clip.ToPeak(0.8);
    }
}

namespace Audio;

/// <summary>
/// The music of the second world: dark and rough, in E minor with the low F of the Phrygian scale. A growling bass
/// throws phrases from the left to the right side and back, like two magnets that push each other away.
/// </summary>
static class Polarity
{
    private const string Harmony = """
        E1 E3 G3 B3 E4 | E1 E3 G3 B3 E4 | F1 F3 A3 C4 F4 | E1 E3 G3 B3 E4 | E1 E3 G3 B3 E4 | E1 E3 G3 B3 E4 | C2 E3 G3 C4 E4 | B1 D#3 F#3 B3 D#4 |
        C2 E3 G3 C4 E4 | D2 F#3 A3 D4 F#4 | E1 G3 B3 E4 G4 | G1 G3 B3 D4 G4 | A1 E3 A3 C4 E4 | C2 E3 G3 C4 E4 | F1 F3 A3 C4 F4 | B1 D#3 F#3 B3 D#4
        """;

    // It begins like the theme of the first world, but the second note is bent down to the F, which turns it sinister.
    private const string Verse = """
        E5:3 F5:3 B5:6 A5:2 G5:2 | E5:4 .:4 E5:2 F5:2 E5:2 D5:2 | F5:3 A5:3 C6:6 B5:2 A5:2 | B5:8 G5:4 E5:4 |
        E5:3 F5:3 B5:6 C6:2 B5:2 | G5:4 .:4 G5:2 A5:2 B5:2 D6:2 | E6:6 D6:2 C6:4 G5:4 | D#6:6 C6:2 B5:4 F#5:4
        """;
    private const string Chorus = """
        G5:3 G5:3 E5:4 G5:2 A5:4 | F#5:6 E5:2 D5:4 F#5:4 | B5:6 A5:2 G5:4 E5:4 | D5:8 .:2 D5:2 E5:2 F#5:2 |
        A5:3 A5:3 E5:4 A5:2 C6:4 | C6:6 B5:2 G5:4 E5:4 | F5:3 A5:3 C6:4 A5:2 C6:4 | B5:6 A5:2 F#5:4 D#5:4
        """;
    private const string LastChorus = """
        G5:3 G5:3 E5:4 G5:2 C6:4 | A5:6 G5:2 F#5:4 A5:4 | B5:3 B5:3 E6:6 D6:2 B5:2 | D6:8 .:2 B5:2 D6:2 E6:2 |
        E6:3 E6:3 C6:4 A5:2 C6:4 | E6:6 D6:2 C6:4 G5:4 | F5:3 A5:3 C6:4 E6:2 F6:4 | D#6:8 B5:4 F#5:4
        """;
    private const string Below = """
        E5:3 E5:3 C5:4 E5:2 E5:4 | D5:6 C5:2 A4:4 D5:4 | G5:6 F#5:2 E5:4 B4:4 | B4:8 .:2 B4:2 C5:2 D5:2 |
        E5:3 E5:3 C5:4 E5:2 A5:4 | G5:6 G5:2 E5:4 C5:4 | C5:3 F5:3 A5:4 F5:2 A5:4 | F#5:6 F#5:2 D#5:4 B4:4
        """;
    private const string Hint = "G4:3 G4:3 E4:4 .:6 | G4:3 G4:3 E4:4 .:2 F4:2 E4:2 | G4:3 G4:3 E4:4 G4:2 A4:4";
    private const string Pickup = ".:10 B4:2 D#5:2 F#5:2";
    private const string Lullaby = """
        E5:8 F5:4 E5:4 | B5:12 G5:4 | A5:8 C6:4 A5:4 | B5:16 | E5:8 F5:4 G5:4 | B5:12 D6:4 | C6:8 G5:4 E5:4 | F#5:8 D#5:8
        """;

    // A limping kick under the verse and a marching one under the chorus, softer where it meets the snare.
    private static readonly string Kicks = Repeat("x.....x.x.x.....x..x..x.x.x...x.", 4) + Repeat("x...o...x...o...x...o...x...o.x.", 4);
    private static readonly string Beats = Kicks.Replace('o', 'x');

    public static Score Compose()
    {
        var score = new Score("world2", 3810, Harmony, sections: 6);
        Clip drums = null!, bass = null!, melody = null!, peak = null!;
        Parallel.Invoke(() => drums = Drum(score), () => bass = Bass(score), () => melody = Melody(score), () => peak = Peak(score));

        //                               riff chorus  verse chorus break chorus
        score.Layer("drums", drums, calm: [0.0, 0.0, 0.0, 0.0, 0.0, 0.0], full: [0.9, 1.0, 0.95, 1.0, 0.45, 1.0]);
        score.Layer("bass", bass, calm: [0.7, 0.7, 0.7, 0.7, 0.5, 0.7], full: [0.9, 1.0, 0.95, 1.0, 0.72, 1.0]);
        score.Layer("melody", melody, calm: [0.75, 0.75, 0.7, 0.7, 0.9, 0.7], full: [1.0, 1.0, 1.0, 1.0, 1.0, 1.0]);
        score.Layer("peak", peak, calm: [0.0, 0.0, 0.0, 0.0, 0.0, 0.0], full: [0.6, 0.9, 0.65, 1.0, 0.45, 1.0]);
        return score;
    }

    private static Clip Drum(Score s)
    {
        Clip kick = Drums.Kick(35, 0.34, 1.3, 2.4), snare = Drums.Snare(52, 0.8, 0.3, 12), clap = Drums.Clap(13);
        Clip hat = Drums.Metal(0.035, 8000, 0.6, 14), open = Drums.Metal(0.2, 6800, 0.55, 15), crash = Drums.Metal(1.9, 3800, 0.45, 16), clank = Clank();
        Clip low = s.Empty(16), high = s.Empty(16);
        s.Beat(low, kick, Kicks, 0, 16);
        s.Beat(low, snare, "....x.......x...", 0, 7, 0.68);
        s.Beat(low, snare, "....x.......x...", 8, 7, 0.82);
        s.Beat(high, clap, "....x.......x...", 8, 8, 0.42);
        s.Beat(high, hat, "o-x-o-x-o-x-o-xo", 0, 8, 0.32, 0.2);
        s.Beat(high, hat, "-x-x-x-x-x-x-x-x", 8, 8, 0.3, -0.25);
        s.Beat(high, open, "..x...x...x...x.", 8, 8, 0.44, 0.12);
        // Metal hits metal, once on each side.
        s.Beat(high, clank, "..........x.....................", 0, 16, 0.26, 0.6);
        s.Beat(high, clank, "...........................o....", 0, 16, 0.26, -0.6);
        high.Place(crash, 0, 0.32, -0.2).Place(crash, 8 * s.Bar, 0.38, 0.2);

        // Before the chorus the snare stutters, and before the start toms fall in groups of three.
        s.Beat(low, snare, "x..x..x.x.x.xxxx", 7, 1, 0.55);
        s.Beat(low, snare, "x...x...........", 15, 1, 0.6);
        int[] fall = [55, 52, 50, 47, 43, 40, 40, 35];
        for (int i = 0; i < 8; i++) low.Place(Drums.Tom(fall[i], 17), 15 * s.Bar + (8 + i) * s.Step, i % 3 == 0 ? 0.65 : 0.45, i % 2 == 0 ? -0.5 : 0.5);
        return low.Place(high, 0).Through(new Compressor(-15, 4, 0.008, 0.1, 2)).Drive(1.9).Loud(-16);
    }

    /// <summary>A hammer on an iron beam.</summary>
    private static Clip Clank()
    {
        Clip clip = Clip.Seconds(0.9);
        Synth.Bell(clip, 0, 71, 0.8, 0, 0.22, 1.414, 5, 0.12);
        Synth.Bell(clip, 0, 65, 0.5, 0, 0.3, 2.77, 6, 0.08);
        return clip.Through(new Reverb(1.1, 0.6, 5000, 0.005, 500), 0.5, 1).Through(Eq.LowCut(700)).ToPeak(0.8);
    }

    private static Clip Bass(Score s)
    {
        var rough = new Patch(Pulse: 0.7, Width: 0.4, Sub: 0.75, Below: 0, Cutoff: 520, Resonance: 1.3, Sweep: 2.6, FilterDecay: 0.13, Track: 0.4, Decay: 0.2, Hold: 0.7, Release: 0.025, Drive: 3.4);
        var grit = new Patch(Voices: 4, Detune: 22, Spread: 1, Pulse: 0.5, Cutoff: 900, Resonance: 1, Sweep: 1.7, FilterDecay: 0.12, Decay: 0.18, Hold: 0.6, Release: 0.03, Drive: 2.8);
        var cold = new Patch(Voices: 7, Detune: 20, Spread: 1, Pulse: 0.4, Width: 0.3, Attack: 0.3, Hold: 0.9, Release: 0.8, Cutoff: 1250, Resonance: 0.8, Track: 0.2);
        Clip bass = s.Empty(16), edge = s.Empty(16), pad = s.Empty(16);
        for (int bar = 0; bar < 16; bar++)
        {
            int[] chord = s.Chord(bar);
            // Sixteenths all the way. A leans on the note, 8 jumps an octave, and f slides in from a semitone above.
            string line = bar >= 8 ? "xoAoxo8oxoAoxo88" : bar % 4 == 3 ? "xooxooxooxoo8off" : "xooxooxoxo8oxoxo";
            for (int i = 0; i < 16; i++)
            {
                int key = chord[0] + line[i] switch { '8' => 12, 'f' => 1, _ => 0 };
                double strength = line[i] switch { 'o' => 0.72, 'A' => 1.05, _ => 1 };
                Synth.Play(bass, rough, bar * s.Bar + i * s.Step, 0.8 * s.Step, key, strength);
                Synth.Play(edge, grit, bar * s.Bar + i * s.Step, 0.7 * s.Step, key + 12, strength * (bar >= 8 ? 0.6 : 0.45));
            }
            foreach (int key in chord[1..]) Synth.Play(pad, cold, bar * s.Bar, 15.5 * s.Step, key, 0.5);
        }
        s.Pump(bass.Through(Eq.LowShelf(55, -2.5), Eq.Bell(110, 1.5)), 0.6, 0.45, Beats).Loud(-17.5);
        edge.Through(Eq.LowCut(170), Eq.Bell(1900, 3));
        s.Pump(edge, 0.6, 0.5, Beats).Loud(-24);
        pad.Through(new Chorus(0.4, 0.0022)).Through(new Reverb(3, 1, 4200, 0.03), 0.4, 0.85).Through(Eq.LowCut(200));
        s.Pump(pad, 0.65, 0.8, Beats).Loud(-26.5);
        return bass.Place(edge, 0).Place(pad, 0);
    }

    private static Clip Melody(Score s)
    {
        // Hollow and nasal, with a rough edge, where the lead of the first world is round.
        var lead = new Patch(Voices: 3, Detune: 14, Spread: 0.4, Saw: 0.7, Pulse: 0.9, Width: 0.3, Attack: 0.006, Decay: 0.4, Hold: 0.8, Release: 0.16, Cutoff: 1900, Resonance: 0.9, Sweep: 1.3, FilterDecay: 0.3, FilterHold: 0.35, Drive: 1.3, Vibrato: 20, Glide: 0.07);
        var second = lead with { Voices = 5, Detune = 18, Spread = 1, Cutoff = 2100, Drive = 0, Vibrato = 10 };
        var stab = new Patch(Voices: 6, Detune: 16, Spread: 0.9, Pulse: 0.5, Width: 0.35, Decay: 0.16, Hold: 0.25, Release: 0.09, Cutoff: 1100, Resonance: 1.1, Sweep: 2.4, FilterDecay: 0.17);
        var pluck = new Patch(Voices: 2, Detune: 9, Spread: 0.3, Saw: 0.4, Pulse: 1, Width: 0.18, Decay: 0.12, Hold: 0.05, Release: 0.08, Cutoff: 900, Resonance: 2, Sweep: 2.4, FilterDecay: 0.1, Track: 0.5);
        Clip song = s.Empty(48), back = s.Empty(48), stabs = s.Empty(48), arp = s.Empty(48), growl = s.Empty(48), bells = s.Empty(48);

        for (int bar = 0; bar < 48; bar++)
        {
            int[] chord = s.Chord(bar);
            int section = bar / 8;
            bool chorus = section % 2 == 1, quiet = section == 4;

            string hits = chorus ? "x..x..x.........x..x..x...x.x..." : "x.....x...x.......x...x.....x...";
            if (!quiet)
                for (int i = 0; i < 16; i++)
                    if (hits[bar % 2 * 16 + i] == 'x')
                        foreach (int key in chord[1..]) Synth.Play(stabs, stab, bar * s.Bar + i * s.Step, 1.2 * s.Step, key + 12, i == 0 ? 0.55 : 0.42);

            // Two hands far apart: one goes up on the left, the other comes down on the right.
            double open = quiet ? 0.35 + (bar - 32) * 0.11 : chorus ? 1.2 : 0.8;
            for (int i = 0; i < 16; i++)
            {
                if (!chorus && !quiet && i % 4 == 3) continue;
                bool isLeft = i % 2 == 0;
                int place = i / 2 % 4;
                Synth.Play(arp, pluck, bar * s.Bar + i * s.Step, 0.6 * s.Step, chord[isLeft ? 1 + place : 4 - place] + (isLeft ? 12 : 24), i % 4 == 0 ? 0.95 : 0.65, isLeft ? -0.75 : 0.75, open: open);
            }

            // Question on the left, answer on the right.
            if (section is 0 or 2)
            {
                bool question = bar % 2 == 0;
                (int Step, double Length, int Up)[] phrase = question ? [(0, 2.6, 0), (3, 2.6, 3), (6, 4.6, 0)] : [(4, 1.7, 0), (6, 1.7, 0), (8, 2.7, 3), (11, 4.4, bar % 4 == 1 ? 1 : 0)];
                foreach ((int step, double length, int up) in phrase)
                    Growl(growl, bar * s.Bar + step * s.Step, length * s.Step, chord[0] + 12 + (up == 3 && chord[0] != 28 ? 4 : up), question ? -0.65 : 0.65, section == 2 ? 0.6 : 1);
            }
            else if (chorus && bar % 4 == 3) Growl(growl, bar * s.Bar + 8 * s.Step, 7 * s.Step, chord[0] + 12, bar % 8 == 3 ? -0.6 : 0.6, 0.8);
        }

        s.Sing(song, lead, Hint, 4, 0.55, open: 0.7);
        // Three notes up the chord pull into the chorus.
        s.Sing(song, lead, Pickup, 7, 0.75);
        s.Sing(song, lead, Pickup, 39, 0.85);
        s.Sing(song, lead, Chorus, 8, 0.9);
        s.Sing(song, lead, Verse, 16, 0.85, transpose: -12);
        s.Sing(song, lead, Chorus, 24);
        s.Sing(back, second, Below, 24, 0.75);
        s.Sing(back, second, Chorus, 24, 0.45, transpose: -12);
        s.Sing(song, lead, LastChorus, 40);
        s.Sing(back, second, Below, 40, 0.75);
        s.Sing(back, second, LastChorus, 40, 0.5, transpose: -12);
        // The break is a music box that has seen better days.
        foreach (Note note in Score.Melody(Lullaby))
            foreach (int up in new[] { 0, 12 }) Synth.Bell(bells, 32 * s.Bar + note.Start * s.Step, note.Key + up, up == 0 ? 0.8 : 0.45, note.Start % 32 < 16 ? -0.3 : 0.3, 1.8, 3.01, 1.8, 0.4);

        growl.Through(Eq.HighCut(5200)).Through(new Reverb(0.9, 0.5, 4000, 0.01, 300), 0.12, 1).Loud(-22.5);
        stabs.Through(new Reverb(1.3, 0.8, 5500, 0.012), 0.3, 1);
        s.Pump(stabs, 0.35, 0.4, Beats).Loud(-23.5);
        arp.Through(new PingPong(3 * s.Step, 0.4, 4500), 0.3, 1);
        s.Pump(arp, 0.4, 0.5, Beats).Loud(-26);
        song.Through(new PingPong(4 * s.Step, 0.35, 3200), 0.24, 1).Through(new Reverb(1.9, 0.9, 5500, 0.03), 0.22, 1).Loud(-18.8);
        back.Through(new Chorus(0.5)).Through(new Reverb(2.2, 1, 5000, 0.03), 0.3, 0.9);
        s.Pump(back, 0.4, 0.6, Beats).Loud(-24);
        bells.Through(new Chorus(0.9, 0.0024)).Through(new PingPong(6 * s.Step, 0.45, 4000), 0.35, 1).Through(new Reverb(3.6, 1, 6000, 0.03), 0.5, 0.9).Loud(-22.5);
        return song.Place(back, 0).Place(stabs, 0).Place(arp, 0).Place(growl, 0).Place(bells, 0);
    }

    /// <summary>A bass that talks. Two narrow filters move the way a mouth does when it says "wow".</summary>
    private static void Growl(Clip to, double start, double length, int key, double pan, double velocity)
    {
        int count = (int)length + Dsp.Rate / 40;
        Osc one = new(0.1), two = new(0.6), under = new(0);
        Filter jaw = default, tongue = default;
        double pitch = Dsp.Pitch(key) / Dsp.Rate;
        double left = Math.Sqrt((1 - pan) / 2) * velocity, right = Math.Sqrt((1 + pan) / 2) * velocity;
        for (int i = 0; i < count; i++)
        {
            double x = i / length;
            if (i % 16 == 0)
            {
                double mouth = Math.Sin(Math.PI * Math.Min(1, Math.Pow(x, 0.7)));
                jaw.Tune(300 + 620 * mouth, 3.2);
                tongue.Tune(750 + 1250 * mouth, 3.2);
            }
            double tone = Math.Tanh(1.8 * (one.Saw(pitch * 1.004) + two.Pulse(pitch * 0.996, 0.3) + 0.6 * under.Saw(pitch * 2.01)));
            double value = Math.Tanh(1.7 * (jaw.Band(tone) * 1.2 + tongue.Band(tone) + 0.12 * tone));
            value *= Math.Min(1, i / 300.0) * Math.Min(1, (count - i) / (Dsp.Rate / 40.0));
            to.Add((int)start + i, value * left, value * right);
        }
    }

    /// <summary>Comes in with nitro and speed: a wall of distorted fifths, an alarm that runs in threes, and a ride cymbal.</summary>
    private static Clip Peak(Score s)
    {
        var wall = new Patch(Voices: 5, Detune: 18, Spread: 1, High: 0.4, Attack: 0.002, Decay: 0.14, Hold: 0.7, Release: 0.04, Cutoff: 3400, Resonance: 0.8, Sweep: 0.6, FilterDecay: 0.1, Drive: 4);
        var alarm = new Patch(Voices: 3, Detune: 10, Spread: 1, Saw: 0.5, Pulse: 1, Width: 0.12, Decay: 0.09, Hold: 0.1, Release: 0.05, Cutoff: 3600, Resonance: 1.6, Sweep: 1, FilterDecay: 0.07);
        Clip chug = s.Empty(16), siren = s.Empty(16), top = s.Empty(16);
        for (int bar = 0; bar < 16; bar++)
        {
            int[] chord = s.Chord(bar);
            string gate = bar < 8 ? "x.xx.xx.x.xx.xxx" : "xxx.xxx.xxx.xxxx";
            for (int i = 0; i < 16; i++)
            {
                if (gate[i] == 'x')
                    foreach (int up in new[] { 24, 31, 36 }) Synth.Play(chug, wall, bar * s.Bar + i * s.Step, (i % 4 == 0 ? 0.9 : 0.6) * s.Step, chord[0] + up, i % 4 == 0 ? 0.5 : 0.36);
                int turn = (bar * 16 + i) % 3;
                Synth.Play(siren, alarm, bar * s.Bar + i * s.Step, 0.55 * s.Step, chord[turn switch { 0 => 4, 1 => 3, _ => 2 }] + 24, turn == 0 ? 1 : 0.55, turn switch { 0 => 0, 1 => -0.8, _ => 0.8 });
            }
        }
        s.Beat(top, Drums.Metal(0.3, 5600, 0.75, 18), "x.o.x.o.x.o.x.o.", 0, 16, 0.3, 0.35);
        s.Beat(top, Drums.Metal(0.028, 9000, 0.3, 19), "-xox-xox-xox-xox", 0, 16, 0.3, -0.35);
        foreach (int bar in new[] { 8, 16 }) top.Place(Drums.Riser(3.5, 500, 8000, 20), bar * s.Bar - 3.5 * Dsp.Rate, 0.3);
        chug.Through(Eq.LowCut(260), Eq.Bell(2400, 2.5)).Through(new Reverb(1, 0.6, 5500, 0.01), 0.14, 1);
        s.Pump(chug, 0.7, 0.6, Beats).Loud(-22);
        siren.Through(new PingPong(3 * s.Step, 0.35, 6000), 0.35, 1).Through(new Reverb(1.6, 0.8), 0.15, 1);
        s.Pump(siren, 0.4, 0.5, Beats).Loud(-26);
        return chug.Place(siren, 0).Place(top.Loud(-28.5), 0);
    }

    private static string Repeat(string pattern, int times) => string.Concat(Enumerable.Repeat(pattern, times));
}

namespace Audio;

/// <summary>
/// The music of the menu: the theme of the game at half speed, as if driving through the night. It starts almost alone
/// on an electric piano, a second melody joins with the beat, then the theme is sung in full, and at the end both
/// melodies play together.
/// </summary>
static class Menu
{
    // Two bars for every chord of the first world, with the bass walking in between.
    private const string Harmony = """
        A1 G3 C4 E4 B4 | G1 G3 C4 E4 A4 | F1 A3 C4 E4 G4 | D2 A3 C4 F4 A4 | C2 G3 D4 E4 G4 | E1 G3 C4 E4 G4 | G1 G3 B3 D4 A4 | B1 G3 B3 D4 G4 |
        A1 A3 C4 E4 G4 | C2 G3 B3 E4 G4 | F1 A3 C4 E4 A4 | A1 A3 C4 F4 A4 | D2 A3 C4 F4 A4 | Bb1 A3 D4 F4 A4 | E1 A3 B3 D4 E4 | E1 G#3 B3 D4 E4
        """;

    // The theme of Orbit, twice as slow and split where the drums drop.
    private const string ThemeStart = """
        A4:6 C5:6 E5:12 D5:4 C5:4 | C5:6 A4:6 C5:8 F5:8 E5:4 | E5:12 D5:4 C5:4 D5:4 E5:8 | D5:12 B4:4 G4:8 B4:4 D5:4
        """;
    private const string ThemeEnd = """
        A4:6 C5:6 E5:12 G5:4 E5:4 | A5:12 G5:4 F5:8 E5:4 F5:4 | F5:8 E5:4 D5:4 D5:4 F5:4 A5:8 | A5:12 B5:4 G#5:8 E5:8
        """;
    private const string Hint = """
        A4:6 C5:6 E5:18 .:2 | C5:6 A4:6 C5:8 F5:12 | E5:12 D5:4 C5:12 .:4 | D5:12 B4:4 G4:14 .:2
        """;

    // The second melody. It fits over the end of the theme, and that is where they meet.
    private const string Second = """
        C5:6 B4:2 C5:4 E5:4 | G5:12 E5:4 | A4:6 G4:2 A4:4 C5:4 | F5:12 C5:4 | A4:6 G4:2 A4:4 D5:4 | F5:10 D5:6 | E5:6 D5:2 B4:4 A4:4 | B4:8 G#4:8
        """;

    public static Score Compose()
    {
        var score = new Score("menu", 5217, Harmony, sections: 4);
        Clip bed = null!, beat = null!, melody = null!;
        Parallel.Invoke(() => bed = Bed(score), () => beat = Beat(score), () => melody = Melody(score));

        //           piano alone, second melody, theme, both
        double[] beds = [0.85, 0.9, 1, 1], beats = [0, 0.8, 1, 1], songs = [1, 0.95, 1, 1];
        score.Layer("bed", bed, beds, beds);
        score.Layer("beat", beat, beats, beats);
        score.Layer("melody", melody, songs, songs);
        return score;
    }

    private static Clip Bed(Score s)
    {
        var wide = new Patch(Voices: 7, Detune: 15, Spread: 0.6, Pulse: 0.2, Attack: 0.5, Hold: 0.95, Release: 1.6, Cutoff: 1700, Resonance: 0.7, Sweep: 0.5, FilterAttack: 1.2, FilterDecay: 3, FilterHold: 0.4, Track: 0.2);
        var round = new Patch(Saw: 0.55, Pulse: 0.25, Sub: 1, Below: 0, Attack: 0.012, Decay: 0.6, Hold: 0.75, Release: 0.14, Cutoff: 330, Resonance: 0.8, Sweep: 1.7, FilterDecay: 0.35, Track: 0.4, Drive: 1.2, Glide: 0.05);
        Clip pad = s.Empty(16), piano = s.Empty(16), bass = s.Empty(16);
        for (int bar = 0; bar < 16; bar++)
        {
            int[] chord = s.Chord(bar);
            foreach (int key in chord[1..]) Synth.Play(pad, wide, bar * s.Bar, 15.8 * s.Step, key, 0.5);

            // A chord rolled from below, then a few of its notes, a little different in every second bar.
            for (int i = 1; i < 5; i++) Piano(piano, bar * s.Bar + (i - 1) * 0.018 * Dsp.Rate, chord[i], 0.62 - 0.03 * i, (i - 2.5) * 0.14);
            (int Step, int Note)[] fill = bar % 2 == 0 ? [(6, 3), (10, 2), (12, 4)] : [(4, 4), (8, 3), (10, 1), (14, 2)];
            foreach ((int at, int note) in fill) Piano(piano, (bar * 16 + at) * s.Step, chord[note], 0.38, (note - 2.5) * 0.2);

            int next = s.Chord(bar + 1)[0];
            Synth.Play(bass, round, bar * s.Bar, 6.5 * s.Step, chord[0]);
            Synth.Play(bass, round, (bar * 16 + 10) * s.Step, 3.6 * s.Step, chord[0], 0.8);
            // Leads into the next bar with a jump to the octave, or every fourth time by already playing the next note.
            Synth.Play(bass, round, (bar * 16 + 14) * s.Step, 1.8 * s.Step, bar % 4 == 3 ? next : chord[0] + 12, 0.6);
        }
        pad.Through(new Chorus(0.4, 0.0022)).Through(new Reverb(3.8, 1, 5500, 0.03, width: 0.7), 0.3, 0.9).Through(Eq.LowCut(200), Eq.Bell(380, -5, 0.6), Eq.HighShelf(1800, 2));
        s.Pump(pad, 0.3, 1.6, "x.........x.....").Loud(-23);
        piano.Through(new Chorus(0.8, 0.0008)).Through(new Reverb(2.8, 0.9, 6000, 0.025, width: 0.7), 0.25, 0.95).Through(Eq.Bell(400, -5, 0.6), Eq.HighShelf(1500, 5)).Loud(-24.5);
        bass.Through(new Compressor(-20, 3)).Loud(-21);
        return bass.Place(pad, 0).Place(piano, 0).Through(new Compressor(-18, 2, 0.02, 0.25));
    }

    private static Clip Beat(Score s)
    {
        Clip kick = Drums.Kick(33, 0.36, 0.6, 1.3).Through(Eq.HighCut(5000));
        Clip snare = Drums.Snare(52, 0.95, 0.42).Through(Eq.HighCut(5000), Eq.Bell(190, 3));
        Clip hat = Drums.Metal(0.05, 6800, 0.3), open = Drums.Metal(0.35, 6000, 0.3), crash = Drums.Metal(2, 4000, 0.3);
        Clip drums = s.Empty(16), top = s.Empty(16), arp = s.Empty(16);
        s.Beat(drums, kick, "x.........x.....x.....o...x.....", 0, 8, 0.95);
        s.Beat(drums, kick, "x.....o...x..o..x.....o...x.....", 8, 8, 0.95);
        s.Beat(drums, snare, "........x.......", 0, 16, 0.75);
        s.Beat(drums, snare, "..............-.", 7, 1, 0.5);
        s.Beat(top, hat, "o.-.o.-.o.-.o.--", 0, 8, 0.5, 0.2);
        s.Beat(top, hat, "o--.o.-.o--.o.--", 8, 8, 0.5, 0.2);
        s.Beat(top, Drums.Metal(0.025, 8000, 0.15, 9), "-.o.-.o.-.o.-.o.", 0, 16, 0.4, -0.45);
        s.Beat(top, open, "......x.........", 0, 16, 0.25, -0.3);
        top.Place(crash, 0, 0.4, 0.25).Place(crash, 8 * s.Bar, 0.4, -0.25);
        foreach ((int at, double note, double pan) in new[] { (10, 50.0, 0.4), (11, 50, 0.4), (12, 45, 0), (14, 40, -0.4) })
            drums.Place(Drums.Tom(note).Through(Eq.HighCut(3500)), 15 * s.Bar + at * s.Step, 0.42, pan);

        var soft = new Patch(Voices: 2, Detune: 6, Spread: 0.6, Saw: 0.7, Pulse: 0.5, Width: 0.4, Attack: 0.006, Decay: 0.3, Hold: 0.1, Release: 0.2, Cutoff: 640, Resonance: 1.1, Sweep: 1.9, FilterDecay: 0.2, Track: 0.5);
        int[] first = [1, 3, 2, 4, 3, 2, 4, 3], later = [1, 2, 3, 4, 3, 4, 2, 3];
        for (int bar = 0; bar < 16; bar++)
        {
            int[] chord = s.Chord(bar);
            // Slowly opens and closes again over sixteen bars.
            double open16 = 1 + 0.35 * Math.Sin(Math.PI * bar / 15);
            for (int i = 0; i < 8; i++)
                Synth.Play(arp, soft, (bar * 16 + i * 2) * s.Step, 1.6 * s.Step, chord[(bar < 8 ? first : later)[i]] + 12, i % 4 == 0 ? 0.9 : 0.6, i % 2 == 0 ? -0.4 : 0.4, open: open16);
        }
        arp.Through(new PingPong(3 * s.Step, 0.5, 2800), 0.55, 1).Through(new Reverb(2.4, 0.9, 5000), 0.2, 1).Through(Eq.LowCut(300), Eq.Bell(500, -3, 0.7)).Loud(-26.5);
        drums.Through(new Compressor(-20, 3, 0.004, 0.18, 3)).Drive(1.7).Loud(-19);
        return drums.Place(top.Loud(-31), 0).Place(arp, 0);
    }

    private static Clip Melody(Score s)
    {
        var lead = new Patch(Voices: 3, Detune: 8, Spread: 0.5, Saw: 0.8, Pulse: 0.5, Width: 0.45, Attack: 0.04, Decay: 0.8, Hold: 0.8, Release: 0.4, Cutoff: 2200, Resonance: 0.8, Sweep: 0.7, FilterAttack: 0.06, FilterDecay: 0.7, FilterHold: 0.4, Track: 0.4, Vibrato: 13, Glide: 0.09);
        var reed = new Patch(Voices: 2, Detune: 5, Spread: 0.4, Saw: 0, Pulse: 1, Width: 0.5, Attack: 0.05, Decay: 0.6, Hold: 0.85, Release: 0.35, Cutoff: 1800, Resonance: 0.7, Sweep: 0.5, FilterDecay: 0.5, FilterHold: 0.5, Track: 0.5, Vibrato: 10, Glide: 0.07);
        var strings = new Patch(Voices: 7, Detune: 14, Spread: 1, Attack: 0.6, Hold: 0.95, Release: 1.2, Cutoff: 2600, Resonance: 0.7, Track: 0.3);
        Clip keys = s.Empty(32), second = s.Empty(32), theme = s.Empty(32), high = s.Empty(32), air = s.Empty(32), road = s.Empty(32);

        foreach (Note note in Score.Melody(Hint)) Piano(keys, note.Start * s.Step, note.Key, 0.95, 0, 2.6);
        // An octave higher and very soft, like a reflection.
        foreach (Note note in Score.Melody(Hint)) Piano(keys, (note.Start + 3) * s.Step, note.Key + 12, 0.28, note.Start % 32 < 16 ? 0.6 : -0.6, 2);
        // Upbeats: one into the second melody, and one that leads from the last bar back to the first.
        foreach (Note note in Score.Melody(".:10 G4:2 B4:2 D5:2")) Piano(keys, 7 * s.Bar + note.Start * s.Step, note.Key, 0.4 + note.Start * 0.02, 0.2);
        foreach (Note note in Score.Melody(".:8 E4:2 G#4:2 B4:2 D5:2")) Piano(keys, 31 * s.Bar + note.Start * s.Step, note.Key, 0.4 + note.Start * 0.02, -0.2);
        s.Sing(second, reed, Second, 8);
        s.Sing(theme, lead, ThemeStart, 16);
        s.Sing(theme, lead, ThemeEnd, 24);
        s.Sing(second, reed, Second, 24, 0.6);
        s.Sing(theme, lead with { Vibrato = 7, Cutoff = 1000 }, ThemeEnd, 24, 0.45, transpose: -12);

        // Strings above the chords carry the second half.
        for (int bar = 16; bar < 32; bar++)
            foreach (int note in new[] { 3, 4 }) Synth.Play(high, strings, bar * s.Bar, 15.8 * s.Step, s.Chord(bar)[note] + 12, bar < 24 ? 0.3 : 0.5);
        // The road under the wheels: steady eighths that open up from the start of the theme to the end.
        var pulse = new Patch(Voices: 3, Detune: 9, Spread: 0.6, Pulse: 0.4, Decay: 0.18, Hold: 0.3, Release: 0.08, Cutoff: 420, Resonance: 1, Sweep: 1.3, FilterDecay: 0.15, Track: 0.3);
        for (int i = 0; i < 16 * 8; i++)
        {
            int[] chord = s.Chord(16 + i / 8);
            Synth.Play(road, pulse, (16 * 16 + i * 2) * s.Step, 1.5 * s.Step, chord[0] + (chord[0] > 35 ? 12 : 24), i % 2 == 0 ? 0.6 : 0.85, open: 0.8 + 1.4 * i / 128.0);
        }
        // Small answers on the piano in the long notes of the theme.
        foreach (int bar in new[] { 17, 19, 21, 23 })
            for (int i = 0; i < 3; i++) Piano(keys, (bar * 16 + 9 + i * 2) * s.Step, s.Chord(bar)[2 + i] + 12, 0.4, 0.5 - i * 0.5, 2);

        foreach (double bar in new[] { 8.0, 24 }) air.Place(Drums.Reverse(2.2).Through(Eq.HighCut(7000)), bar * s.Bar - 2.2 * Dsp.Rate, 0.5);
        air.Place(Drums.Impact(33, 3).Through(Eq.HighCut(2500)), 8 * s.Bar, 0.4).Place(Drums.Impact(33, 3).Through(Eq.HighCut(2500)), 16 * s.Bar, 0.5);

        keys.Through(new PingPong(6 * s.Step, 0.4, 3000), 0.3, 1).Through(new Reverb(3.6, 1, 6500, 0.03, width: 0.8), 0.35, 0.95).Through(Eq.Bell(420, -4, 0.6), Eq.HighShelf(1500, 5)).Loud(-21);
        second.Through(new PingPong(6 * s.Step, 0.35, 2600), 0.25, 1).Through(new Reverb(3, 1, 4800, 0.03, width: 0.8), 0.3, 1).Through(Eq.Bell(520, -4, 0.7), Eq.HighShelf(1800, 1.5)).Loud(-21.5);
        theme.Through(new Chorus(0.5, 0.001)).Through(new PingPong(6 * s.Step, 0.4, 2600), 0.3, 1).Through(new Reverb(3.2, 1, 4800, 0.04, width: 0.8), 0.3, 1).Through(Eq.Bell(520, -4, 0.7), Eq.HighShelf(1800, 1.5)).Loud(-19);
        high.Through(new Chorus(0.35)).Through(new Reverb(3.6, 1, 5000, 0.03), 0.5, 0.8).Loud(-27);
        return keys.Place(second, 0).Place(theme, 0).Place(high, 0).Place(road.Through(new PingPong(3 * s.Step, 0.35, 2500), 0.25, 1).Loud(-27), 0).Place(air.Loud(-32), 0);
    }

    /// <summary>An electric piano: soft at the bottom, with a little chime when a note is struck.</summary>
    private static void Piano(Clip to, double start, double key, double velocity, double pan, double fade = 1.8)
    {
        Synth.Bell(to, start, key, velocity, pan, fade, ratio: 1, bright: 1.5, brightFade: 0.8);
        Synth.Bell(to, start, key, velocity * 0.1, pan, 0.4, ratio: 7, bright: 0.6, brightFade: 0.1);
    }
}

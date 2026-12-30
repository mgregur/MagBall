namespace Audio;

/// <summary>
/// The music of the first world: bright and heroic. It introduces the theme of the game, which returns in the others.
/// Eight bars of verse and eight of chorus take turns, and in between the drums drop out once.
/// </summary>
static class Orbit
{
    private const string Harmony = """
        A1 A3 C4 E4 A4 | F1 A3 C4 F4 A4 | C2 G3 C4 E4 G4 | G1 G3 B3 D4 G4 | A1 A3 C4 E4 A4 | F1 A3 C4 F4 A4 | D2 A3 D4 F4 A4 | E1 G#3 B3 E4 G#4 |
        F1 A3 C4 F4 A4 | G1 B3 D4 G4 B4 | A1 A3 C4 E4 B4 | C2 G3 C4 E4 G4 | F1 A3 C4 F4 A4 | G1 B3 D4 G4 B4 | A1 C4 E4 A4 C5 | E1 B3 D4 E4 G#4
        """;

    // The theme: a run up to the fifth in the rhythm 3-3-6-2-2.
    private const string Verse = """
        A4:3 C5:3 E5:6 D5:2 C5:2 | C5:3 A4:3 C5:4 F5:4 E5:2 | E5:6 D5:2 C5:2 D5:2 E5:4 | D5:6 B4:2 G4:4 B4:2 D5:2 |
        A4:3 C5:3 E5:6 G5:2 E5:2 | A5:6 G5:2 F5:4 E5:2 F5:2 | F5:3 E5:3 D5:4 F5:2 A5:4 | G#5:6 B5:2 E5:8
        """;
    private const string Chorus = """
        A5:6 C6:2 A5:4 G5:4 | B5:6 D6:2 B5:4 A5:4 | C6:6 B5:2 A5:4 E5:4 | G5:8 E5:4 G5:4 |
        A5:3 A5:3 C6:6 A5:2 C6:2 | D6:6 C6:2 B5:4 G5:4 | A5:6 B5:2 C6:4 E6:4 | E6:4 D6:4 B5:4 G#5:4
        """;
    private const string Below = """
        F5:6 A5:2 F5:4 E5:4 | G5:6 B5:2 G5:4 F5:4 | A5:6 G5:2 E5:4 C5:4 | E5:8 C5:4 E5:4 |
        F5:3 F5:3 A5:6 F5:2 A5:2 | B5:6 A5:2 G5:4 D5:4 | E5:6 G5:2 A5:4 C6:4 | B5:4 B5:4 G#5:4 E5:4
        """;
    private const string Answer = """
        .:8 C5:4 A4:4 | .:8 D5:4 B4:4 | .:4 E5:6 D5:2 C5:4 | .:8 E5:2 D5:2 C5:4 | .:8 C5:4 F5:4 | .:8 D5:4 G5:4 | .:4 E5:4 C5:4 A4:4 | B4:8 G#4:8
        """;

    public static Score Compose()
    {
        var score = new Score("world1", 4068, Harmony, sections: 6);
        Clip drums = null!, bass = null!, melody = null!, peak = null!;
        Parallel.Invoke(() => drums = Drum(score), () => bass = Bass(score), () => melody = Melody(score), () => peak = Peak(score));

        //                               verse chorus  verse chorus break chorus
        score.Layer("drums", drums, calm: [0.0, 0.0, 0.0, 0.0, 0.0, 0.0], full: [1.0, 1.0, 1.0, 1.0, 0.45, 1.0]);
        score.Layer("bass", bass, calm: [0.7, 0.7, 0.7, 0.7, 0.6, 0.7], full: [1.0, 1.0, 1.0, 1.0, 0.8, 1.0]);
        score.Layer("melody", melody, calm: [0.8, 0.8, 0.7, 0.7, 0.9, 0.7], full: [1.0, 1.0, 1.0, 1.0, 1.0, 1.0]);
        score.Layer("peak", peak, calm: [0.0, 0.0, 0.0, 0.0, 0.0, 0.0], full: [0.7, 0.9, 0.8, 1.0, 0.7, 1.0]);
        return score;
    }

    private static Clip Drum(Score s)
    {
        Clip kick = Drums.Kick(33), snare = Drums.Snare(55), clap = Drums.Clap(), hat = Drums.Metal(0.045), open = Drums.Metal(0.28, 6500), crash = Drums.Metal(1.7, 4200, 0.4);
        Clip low = s.Empty(16), high = s.Empty(16);
        s.Beat(low, kick, "x...x...x...x...x...x...x...x.o.", 0, 16, 1);
        s.Beat(low, snare, "....x.......x...", 0, 16, 0.62);
        s.Beat(high, clap, "....x.......x...", 0, 16, 0.22);
        s.Beat(high, snare, "..............-.........-.......", 8, 7, 0.4);
        s.Beat(high, hat, "o.-.o.-.o.-.o.--", 0, 16, 0.34, 0.15);
        s.Beat(high, open, "..x...x...x...x.", 0, 16, 0.24, -0.12);
        s.Beat(high, hat, "-x-x-x-x-x-x-x-x", 8, 8, 0.14, -0.35);
        high.Place(crash, 0, 0.34, 0.2).Place(crash, 8 * s.Bar, 0.3, -0.2);

        // Rolling toms at the end of every eight bars, and a longer roll before the whole thing starts over.
        int[] fall = [57, 57, 53, 53, 48, 48, 45, 41];
        for (int i = 0; i < 4; i++) low.Place(Drums.Tom(fall[i * 2]), 7 * s.Bar + (12 + i) * s.Step, 0.5, 0.5 - i * 0.3);
        for (int i = 0; i < 8; i++) low.Place(Drums.Tom(fall[i]), 15 * s.Bar + (8 + i) * s.Step, 0.55, 0.6 - i * 0.17);
        for (int i = 0; i < 8; i++) high.Place(snare, 15 * s.Bar + (8 + i) * s.Step, 0.12 + 0.035 * i);
        return low.Place(high, 0).Through(new Compressor(-14, 3, 0.012, 0.12, 2)).Drive(1.5).Loud(-16);
    }

    private static Clip Bass(Score s)
    {
        var saw = new Patch(Pulse: 0.5, Sub: 0.9, Below: 0, Cutoff: 420, Resonance: 1.1, Sweep: 2.3, FilterDecay: 0.2, Track: 0.4, Decay: 0.25, Hold: 0.75, Release: 0.04, Drive: 1.6);
        var wide = new Patch(Voices: 7, Detune: 17, Spread: 1, Pulse: 0.25, Attack: 0.18, Hold: 0.9, Release: 0.7, Cutoff: 1500, Resonance: 0.7, Track: 0.2);
        Clip bass = s.Empty(16), pad = s.Empty(16);
        for (int bar = 0; bar < 16; bar++)
        {
            int[] chord = s.Chord(bar);
            // Straight eighths with a jump to the octave at the end of each half. The chorus rolls in sixteenths.
            string line = bar < 8 ? "x.o.x.o.x.o.x.8." : "x.oox.oox.oox.88";
            for (int i = 0; i < 16; i++)
            {
                if (line[i] == '.') continue;
                int key = chord[0] + (line[i] == '8' ? 12 : 0);
                Synth.Play(bass, saw, bar * s.Bar + i * s.Step, (bar < 8 ? 1.5 : 0.85) * s.Step, key, line[i] == 'o' ? 0.75 : 1);
            }
            foreach (int key in chord[1..]) Synth.Play(pad, wide, bar * s.Bar, 15.5 * s.Step, key, 0.5);
        }
        s.Pump(bass, 0.55, 0.5).Loud(-18);
        pad.Through(new Chorus()).Through(new Reverb(2.6, 1, 5000, 0.03), 0.35, 0.85).Through(Eq.LowCut(180));
        s.Pump(pad, 0.7, 0.85).Loud(-25);
        return bass.Place(pad, 0);
    }

    private static Clip Melody(Score s)
    {
        var pluck = new Patch(Voices: 2, Detune: 7, Spread: 0.5, Pulse: 0.5, Width: 0.35, Decay: 0.22, Hold: 0.12, Release: 0.12, Cutoff: 700, Resonance: 1.5, Sweep: 2.6, FilterDecay: 0.16, Track: 0.5);
        var lead = new Patch(Voices: 3, Detune: 9, Spread: 0.45, Pulse: 0.6, Width: 0.42, Attack: 0.012, Decay: 0.5, Hold: 0.75, Release: 0.22, Cutoff: 2300, Resonance: 0.9, Sweep: 1, FilterDecay: 0.4, FilterHold: 0.4, Vibrato: 16, Glide: 0.05);
        var second = lead with { Voices = 5, Detune = 16, Spread = 1, Cutoff = 1700, Vibrato = 9 };
        var brass = new Patch(Voices: 6, Detune: 13, Spread: 0.9, Pulse: 0.3, Attack: 0.02, Decay: 0.35, Hold: 0.6, Release: 0.25, Cutoff: 900, Sweep: 1.9, FilterAttack: 0.05, FilterDecay: 0.5, FilterHold: 0.3);
        Clip arp = s.Empty(48), song = s.Empty(48), back = s.Empty(48), bells = s.Empty(48);

        int[] walk = [1, 2, 3, 4, 2, 3, 4, 3, 1, 2, 4, 3, 2, 3, 4, 2];
        for (int bar = 0; bar < 48; bar++)
        {
            int[] chord = s.Chord(bar);
            int section = bar / 8;
            // It starts closed, opens with the first chorus, and closes again for the break.
            double open = section switch { 0 => 0.6 + bar * 0.06, 4 => 0.45 + (bar - 32) * 0.05, _ => 1.15 };
            for (int i = 0; i < 16; i++)
            {
                if (section == 4 && i % 2 == 1) continue;
                double accent = i % 16 is 0 or 3 or 6 or 10 or 13 ? 1 : 0.62;
                Synth.Play(arp, pluck, bar * s.Bar + i * s.Step, 0.8 * s.Step, chord[walk[i]] + 12, accent, i % 2 == 0 ? -0.35 : 0.35, open: open);
            }
        }

        s.Sing(song, lead, Answer, 8, 0.75);
        s.Sing(song, lead, Verse, 16);
        s.Sing(song, lead, Chorus, 24);
        s.Sing(back, second, Below, 24, 0.7);
        s.Sing(song, lead, Chorus, 40);
        s.Sing(back, second, Below, 40, 0.75);
        s.Sing(back, second, Chorus, 40, 0.5, transpose: -12);
        // The theme alone on bells, once as a hint at the start and once in the break.
        foreach (Note note in Score.Melody(Verse).Where(n => n.Start < 64)) Synth.Bell(bells, 4 * s.Bar + note.Start * s.Step, note.Key + 12, 0.5, 0.2);
        foreach (Note note in Score.Melody(Verse)) Synth.Bell(bells, 32 * s.Bar + note.Start * s.Step, note.Key + 12, 0.75, -0.15, 1.6);
        foreach (int bar in new[] { 24, 28, 40, 44 })
            foreach (int hit in new[] { 0, 3, 6, 16, 19, 22 })
                foreach (int key in s.Chord(bar + hit / 16)[1..]) Synth.Play(back, brass, bar * s.Bar + hit * s.Step, 2.2 * s.Step, key + 12, 0.38);

        arp.Through(new PingPong(3 * s.Step, 0.45), 0.4, 1);
        s.Pump(arp, 0.45, 0.6).Loud(-24);
        song.Through(new PingPong(6 * s.Step, 0.35, 3000), 0.28, 1).Through(new Reverb(2.2, 0.9, 5500, 0.035), 0.24, 1).Loud(-19);
        back.Through(new Chorus(0.45)).Through(new Reverb(2.4, 1, 5000, 0.03), 0.3, 0.9);
        s.Pump(back, 0.4, 0.6).Loud(-24);
        bells.Through(new PingPong(4 * s.Step, 0.5, 5000), 0.35, 1).Through(new Reverb(3.2, 1, 7000, 0.03), 0.45, 0.9).Loud(-24);
        return arp.Place(song, 0).Place(back, 0).Place(bells, 0);
    }

    /// <summary>Comes in with nitro and speed: a chopped wall of sound, a fast sparkle and a second hi-hat.</summary>
    private static Clip Peak(Score s)
    {
        var wall = new Patch(Voices: 9, Detune: 24, Spread: 1, High: 0.4, Attack: 0.003, Decay: 0.2, Hold: 0.8, Release: 0.06, Cutoff: 4200, Resonance: 0.7, Track: 0.2);
        var spark = new Patch(Voices: 2, Detune: 6, Spread: 1, Saw: 0, Pulse: 1, Width: 0.25, Decay: 0.1, Hold: 0, Release: 0.05, Cutoff: 3000, Resonance: 1.2, Sweep: 1.2, FilterDecay: 0.08);
        Clip chops = s.Empty(16), sparks = s.Empty(16), top = s.Empty(16);
        for (int bar = 0; bar < 16; bar++)
        {
            int[] chord = s.Chord(bar);
            const string gate = "x.xxx.xx.xx.xxx.";
            for (int i = 0; i < 16; i++)
            {
                if (gate[i] == 'x') foreach (int key in chord[1..]) Synth.Play(chops, wall, bar * s.Bar + i * s.Step, 0.7 * s.Step, key + 12, i % 4 == 2 ? 0.5 : 0.36);
                Synth.Play(sparks, spark, bar * s.Bar + i * s.Step, 0.6 * s.Step, chord[1 + (i * 3 + bar) % 4] + (i % 4 == 3 ? 36 : 24), i % 4 == 0 ? 0.9 : 0.6, i % 2 == 0 ? 0.7 : -0.7);
            }
        }
        Clip shaker = Drums.Metal(0.03, 9000, 0.2, 9);
        s.Beat(top, shaker, "xoxoxoxoxoxoxoxo", 0, 16, 0.3, 0.3);
        top.Place(Drums.Reverse(1.6), 8 * s.Bar - 1.6 * Dsp.Rate, 0.35).Place(Drums.Reverse(1.6), 16 * s.Bar - 1.6 * Dsp.Rate, 0.35);
        chops.Through(new Reverb(1.6, 0.8, 6000, 0.02), 0.22, 1).Through(Eq.LowCut(320));
        s.Pump(chops, 0.75, 0.8).Loud(-23);
        sparks.Through(new PingPong(3 * s.Step, 0.4, 6000), 0.4, 1).Loud(-27);
        return chops.Place(sparks, 0).Place(top.Loud(-30), 0);
    }
}

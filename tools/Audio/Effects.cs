namespace Audio;

interface IEffect
{
    (double Left, double Right) Run(double left, double right);
}

/// <summary>A row of equalizers for each side.</summary>
sealed class Desk(Eq[] knobs) : IEffect
{
    private readonly Eq[] _left = [.. knobs], _right = [.. knobs];

    public (double, double) Run(double left, double right)
    {
        for (int i = 0; i < _left.Length; i++)
        {
            left = _left[i].Run(left);
            right = _right[i].Run(right);
        }
        return (left, right);
    }
}

/// <summary>
/// A room. The sound is smeared by four short echoes per side and then runs around in sixteen lines of different lengths,
/// which all feed each other and lose their high tones bit by bit.
/// </summary>
sealed class Reverb : IEffect
{
    private const int Lines = 16;
    private readonly float[][] _line = new float[Lines][], _smear = new float[8][];
    private readonly int[] _at = new int[Lines], _smearAt = new int[8];
    private readonly double[] _gain = new double[Lines], _dull = new double[Lines], _out = new double[Lines];
    private readonly float[] _before;
    private readonly double _damp, _width;
    private int _beforeAt;
    private double _time;
    private Eq _cutLeft, _cutRight;

    /// <param name="seconds">Until the sound has faded by 60 dB.</param>
    /// <param name="size">1 is a large hall.</param>
    /// <param name="bright">Where the high tones start to fade faster, in Hz.</param>
    /// <param name="wait">Seconds before the room answers. Keeps the sound itself clear.</param>
    public Reverb(double seconds, double size = 1, double bright = 6000, double wait = 0.02, double lowCut = 250, double width = 1)
    {
        double[] lengths = [29.7, 32.3, 35.1, 37.9, 41.3, 44.9, 47.3, 51.1, 54.7, 58.1, 61.9, 65.3, 69.1, 73.7, 78.1, 83.3];
        for (int i = 0; i < Lines; i++)
        {
            double milliseconds = lengths[i] * (0.25 + 0.75 * size);
            _line[i] = new float[(int)(milliseconds / 1000 * Dsp.Rate) + 64];
            _gain[i] = Math.Pow(10, -3 * milliseconds / 1000 / seconds);
        }
        double[] smears = [4.77, 3.59, 12.73, 9.31, 5.03, 3.83, 11.9, 9.97];
        for (int i = 0; i < 8; i++) _smear[i] = new float[(int)(smears[i] * (0.4 + 0.6 * size) / 1000 * Dsp.Rate)];
        _before = new float[2 * Math.Max(1, (int)(wait * Dsp.Rate))];
        _damp = 1 - Math.Exp(-Math.Tau * bright / Dsp.Rate);
        _width = width;
        _cutLeft = _cutRight = Eq.LowCut(lowCut);
    }

    public (double, double) Run(double left, double right)
    {
        (double early, double other) = (_before[_beforeAt], _before[_beforeAt + 1]);
        (_before[_beforeAt], _before[_beforeAt + 1]) = ((float)_cutLeft.Run(left), (float)_cutRight.Run(right));
        _beforeAt = (_beforeAt + 2) % _before.Length;

        for (int i = 0; i < 4; i++) early = Smear(i, early, i < 2 ? 0.72 : 0.6);
        for (int i = 4; i < 8; i++) other = Smear(i, other, i < 6 ? 0.72 : 0.6);

        _time += 1.0 / Dsp.Rate;
        double sum = 0;
        for (int i = 0; i < Lines; i++)
        {
            float[] line = _line[i];
            // Every line slowly changes its length a little. Without this, long rooms ring like metal.
            double shift = 24 + 20 * Math.Sin(Math.Tau * (0.31 + 0.057 * i) * _time + i * 2.4);
            int whole = (int)shift;
            double part = shift - whole;
            int from = _at[i] + whole;
            if (from >= line.Length) from -= line.Length;
            int next = from + 1 == line.Length ? 0 : from + 1;
            double value = line[from] * (1 - part) + line[next] * part;
            _dull[i] += _damp * (value - _dull[i]);
            sum += _out[i] = _dull[i] * _gain[i];
        }

        sum *= 2.0 / Lines;
        double toLeft = 0, toRight = 0;
        for (int i = 0; i < Lines; i++)
        {
            bool isLeft = i % 2 == 0;
            double sign = (i / 2) % 2 == 0 ? 1 : -1;
            if (isLeft) toLeft += _out[i] * sign;
            else toRight += _out[i] * sign;
            _line[i][_at[i]] = (float)(_out[i] - sum + (isLeft ? early : other) * 0.5);
            if (++_at[i] == _line[i].Length) _at[i] = 0;
        }
        double middle = (toLeft + toRight) / 2, side = (toLeft - toRight) / 2 * _width;
        return ((middle + side) * 0.6, (middle - side) * 0.6);
    }

    private double Smear(int i, double value, double amount)
    {
        float[] line = _smear[i];
        double old = line[_smearAt[i]], into = value - old * amount;
        line[_smearAt[i]] = (float)into;
        if (++_smearAt[i] == line.Length) _smearAt[i] = 0;
        return old + into * amount;
    }
}

/// <summary>Repeats that jump from side to side and get duller every time.</summary>
sealed class PingPong(double samples, double feedback, double bright = 3500, double lowCut = 300) : IEffect
{
    private readonly float[] _left = new float[(int)samples], _right = new float[(int)samples];
    private Eq _dullLeft = Eq.HighCut(bright), _dullRight = Eq.HighCut(bright), _thinLeft = Eq.LowCut(lowCut), _thinRight = Eq.LowCut(lowCut);
    private int _at;

    public (double, double) Run(double left, double right)
    {
        double fromLeft = _left[_at], fromRight = _right[_at];
        // Everything enters on the left, so the first repeat is always on one side.
        _left[_at] = (float)(_thinLeft.Run(_dullLeft.Run((left + right) * 0.5 + fromRight * feedback)));
        _right[_at] = (float)(_thinRight.Run(_dullRight.Run(fromLeft)));
        if (++_at == _left.Length) _at = 0;
        return (fromLeft, fromRight);
    }
}

/// <summary>Copies that drift slightly out of tune, the opposite way on each side. This is what makes old synthesizers sound wide.</summary>
sealed class Chorus(double speed = 0.6, double depth = 0.0018, double delay = 0.006) : IEffect
{
    private readonly float[] _left = new float[8192], _right = new float[8192];
    private int _at;
    private double _time;

    public (double, double) Run(double left, double right)
    {
        _left[_at] = (float)left;
        _right[_at] = (float)right;
        double wave = Math.Sin(Math.Tau * speed * _time);
        _time += 1.0 / Dsp.Rate;
        double shiftedLeft = Read(_left, (delay + depth * wave) * Dsp.Rate), shiftedRight = Read(_right, (delay - depth * wave) * Dsp.Rate);
        _at = (_at + 1) & 8191;
        return (0.7 * (left + shiftedLeft), 0.7 * (right + shiftedRight));
    }

    private double Read(float[] line, double back)
    {
        double at = _at - back + 8192;
        int whole = (int)at;
        double part = at - whole;
        return line[whole & 8191] * (1 - part) + line[(whole + 1) & 8191] * part;
    }
}

/// <summary>Turns loud moments down a little, which glues the parts together and lets everything be louder.</summary>
sealed class Compressor(double threshold, double ratio, double attack = 0.01, double release = 0.15, double makeUp = 0) : IEffect
{
    private readonly double _attack = 1 - Math.Exp(-1 / (attack * Dsp.Rate)), _release = 1 - Math.Exp(-1 / (release * Dsp.Rate)), _up = Dsp.Db(makeUp);
    private double _level, _reduction;

    public (double, double) Run(double left, double right)
    {
        double power = Math.Max(left * left, right * right);
        _level += (power - _level) * 0.002;
        double over = 10 * Math.Log10(_level + 1e-12) - threshold;
        double wanted = over <= 0 ? 0 : over * (1 - 1 / ratio);
        _reduction += (wanted - _reduction) * (wanted > _reduction ? _attack : _release);
        double gain = Dsp.Db(-_reduction) * _up;
        return (left * gain, right * gain);
    }
}

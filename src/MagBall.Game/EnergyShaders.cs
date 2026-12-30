namespace MagBall.Game;

/// <summary>
/// What everything made of light looks like. All of these are drawn by <see cref="QuadBatch"/>, which explains the
/// inputs. <c>pixel</c> is the size of a pixel in the world, for smooth edges at every resolution.
/// </summary>
internal static class EnergyShaders
{
    private const string Lines = """
        uniform float pixel;
        uniform float gain;
        // 1 on a line of this half width around zero, with a smooth edge.
        float line(float distance, float width)
        {
            return 1.0 - smoothstep(width, width + pixel * 1.5, abs(distance));
        }
        // A line that never gets thinner than a pixel. It gets fainter instead, so it doesn't flicker.
        float hair(float distance, float width)
        {
            float seen = max(width, pixel * 0.6);
            return line(distance, seen) * width / seen;
        }
        float halo(float distance, float reach)
        {
            float part = distance / reach;
            return exp(-part * part);
        }

        """;

    /// <summary>Rings, waves and tracks. data: kind, half the size of the square, an angle or a length.</summary>
    public const string Fields = Lines + """
        void main()
        {
            float kind = data.x;
            vec2 p = uv * data.y;
            float d = length(p);
            float angle = atan(p.y, p.x);
            float light = 0.0, white = 0.0;

            if (kind < 1.5)
            {
                // The ring of a held or targeted magnet. The ball settles exactly on the line. data.z is where the
                // ball is, or below -9 if it isn't there yet.
                const float ring = 2.5;
                float spin = kind < 0.5 ? 1.0 : -1.0;
                float behind = fract((data.z - angle) * spin / 6.28319); // 0 at the ball, growing backwards along its way
                float comet = data.z < -9.0 ? 0.0 : exp(-behind * 5.0);
                float dash = smoothstep(0.25, 0.4, abs(fract(angle * 24.0 / 6.28319 - time * 1.4 * spin) - 0.5) * 2.0);
                light = hair(d - ring, 0.035) * (0.45 + 0.5 * dash + 1.1 * comet);
                white = hair(d - ring, 0.03) * comet * 0.8;
                light += halo(d - ring, 0.16) * (0.13 + 0.4 * comet);
                float inside = step(d, ring) * smoothstep(0.55, 1.0, d);
                light += inside * exp((d - ring) * 2.2) * 0.13;
                light += hair(d - ring - 0.22, 0.012) * 0.35 * smoothstep(0.6, 0.75, abs(fract(angle * 72.0 / 6.28319) - 0.5) * 2.0);

                // Field lines of a bar magnet that slowly turns: r = L * sin(a)^2 for every line.
                float turned = angle - time * 0.35 * spin;
                float s = sin(turned);
                float lines = log(d / (s * s + 0.015)) * 2.6;
                float slope = 2.6 * sqrt(1.0 + 4.0 / (s * s + 0.02)) / max(d, 0.3);
                float close = abs(fract(lines - time * 0.25) - 0.5) / slope;
                light += inside * hair(close, 0.011) * 0.42 * smoothstep(ring, 1.3, d) * smoothstep(0.3, 0.75, abs(s)); // crowded near the poles
            }
            else if (kind < 2.5)
            {
                // An idle magnet: dots where the ring would be, and a thin collar.
                float dots = abs(fract(angle * 40.0 / 6.28319) - 0.5) * 6.28319 / 40.0 * d;
                light = (1.0 - smoothstep(0.02, 0.02 + pixel * 1.5, length(vec2(dots, d - 2.5)))) * 0.5;
                light += hair(d - 0.86, 0.018) * 0.55 + halo(d - 0.7, 0.25) * 0.12;
            }
            else if (kind < 3.5)
            {
                // Four brackets around a magnet in reach. On the one that a click would grab, data.z is 1, and they turn
                // and breathe to catch the eye. On the others they are thin and still.
                float breath = 0.5 + 0.5 * sin(time * 5.0) * data.z;
                float r = 1.12 + 0.07 * breath;
                float corner = abs(fract((angle + time * 0.5 * data.z) * 4.0 / 6.28319) - 0.5) * 2.0;
                float arc = smoothstep(0.5, 0.5 + pixel * 2.0, corner);
                light = line(d - r, mix(0.022, 0.045, data.z)) * arc * mix(0.6, 1.0, data.z) + halo(d - r, 0.17) * (0.12 + 0.5 * arc) * data.z;
                float tick = abs(fract((angle + time * 0.5 * data.z) * 4.0 / 6.28319) - 0.0);
                tick = min(tick, 1.0 - tick) * 1.5708 * d;
                light += line(tick, 0.03) * step(r, d) * step(d, r + 0.22) * data.z;
                white = line(d - r, 0.03) * arc * (0.3 + 0.4 * breath) * data.z;
            }
            else if (kind < 4.5)
            {
                // Waves running away from a repeller. data.z is 1 when it is pushing or about to.
                float reach = data.y - 0.2;
                float strong = data.z;
                float x = (d - 0.6) / (reach - 0.6);
                float wave = fract(x * mix(2.0, 4.0, strong) - time * mix(0.35, 1.6, strong));
                float front = smoothstep(0.0, 0.85, wave) * (1.0 - smoothstep(0.97 - pixel, 1.0, wave));
                float petals = 0.55 + 0.45 * cos(angle * 8.0);
                float fade = step(0.0, x) * max(0.0, 1.0 - x);
                light = front * front * front * fade * fade * petals * mix(0.45, 0.95, strong);
                light += hair(d - 1.32, 0.018) * 0.5 * smoothstep(0.1, 0.4, petals);
            }
            else if (kind < 5.5)
            {
                // How far the free ball reaches. data.z is the direction of the target, or below -9 without one.
                const float reach = 8.0;
                float away = abs(d - reach);
                if (away > 0.6) { finalColor = vec4(0.0); return; }
                float dash = smoothstep(0.3, 0.3 + pixel * 3.0, abs(fract(angle * 90.0 / 6.28319 + time * 0.12) - 0.5) * 2.0);
                float facing = 0.0;
                if (data.z > -9.0) facing = pow(max(0.0, cos(angle - data.z)), 120.0);
                light = hair(away, 0.022) * dash * (0.3 + 0.5 * facing);
                light += hair(away, 0.03 + 0.03 * facing) * facing * 0.4 + halo(away, 0.2) * facing * 0.2;
                white = hair(away, 0.03) * facing * 0.15;
            }
            else
            {
                // The way something drifts along. data.y is half its thickness and data.z half its length.
                vec2 q = vec2(uv.x * data.z, uv.y * data.y);
                float end = data.z - data.y; // the end stops need room for their ring
                float dash = smoothstep(0.35, 0.35 + pixel * 3.0, abs(fract(q.x * 1.6) - 0.5) * 2.0);
                float along = step(abs(q.x), end - 0.2);
                light = hair(q.y, 0.022) * along * (0.35 + 0.45 * dash) + halo(q.y, 0.12) * along * 0.12;
                float stop = length(vec2(abs(q.x) - end, q.y));
                light += hair(stop - 0.17, 0.025) * 0.9 + (1.0 - smoothstep(0.05, 0.05 + pixel * 1.5, stop)) * 0.9;
            }
            finalColor = vec4((tint.rgb * light + vec3(white)) * tint.a * gain, 0.0);
        }
        """;

    /// <summary>The way out: a whirlpool of light behind a ring.</summary>
    public const string Exit = Lines + Shaders.Noise + """
        void main()
        {
            const float ring = 1.5;
            vec2 p = uv * data.y;
            float d = length(p), angle = atan(p.y, p.x);
            float x = d / ring;
            float inside = 1.0 - smoothstep(ring - pixel, ring + pixel, d);

            // Noise on a circle has no seam. Adding the depth makes it fall inwards.
            float depth = log(max(x, 0.02));
            float turn = angle + depth * 2.4 + time * 0.9;
            vec2 around = vec2(cos(turn), sin(turn));
            float cloud = clouds(around * 2.2 + vec2(depth * 1.8 + time * 0.55, 3.0));
            float fine = noise(around * 7.0 + vec2(depth * 5.0 + time * 1.6, 9.0));
            float arms = 0.5 + 0.5 * cos(turn * 3.0 + (cloud - 0.5) * 5.0);
            arms = pow(arms, 2.2);
            float mist = arms * (0.35 + 0.9 * cloud) * smoothstep(0.02, 0.35, x) * (0.35 + 0.65 * x);
            vec3 deep = tint.rgb * vec3(0.42, 0.22, 0.85);
            vec3 color = deep * (0.10 + 0.55 * cloud * cloud) * smoothstep(0.0, 0.5, x);
            color += mix(deep, tint.rgb, arms) * mist * 1.1 * (1.0 - 0.55 * smoothstep(0.6, 1.0, x));
            color += vec3(1.0, 0.92, 1.0) * pow(arms * fine, 3.0) * 0.8 * smoothstep(0.15, 0.6, x) * smoothstep(1.0, 0.7, x);
            color += mix(tint.rgb, vec3(1.0), 0.6) * (exp(-x * x * 26.0) * 0.95 + exp(-x * 5.0) * 0.3);
            color *= inside;

            // The ring: bright glints chase each other around it.
            float glint = pow(0.5 + 0.5 * cos(angle * 2.0 - time * 1.7), 6.0);
            float outer = step(ring, d);
            color += tint.rgb * line(d - ring, 0.055) * (0.85 + 0.4 * glint) + vec3(1.0) * line(d - ring, 0.022) * (0.3 + 0.7 * glint);
            color += tint.rgb * hair(d - ring - 0.2, 0.014) * (0.35 + 0.5 * smoothstep(0.3, 0.5, abs(fract(angle * 30.0 / 6.28319 + time * 0.3) - 0.5)));
            color += tint.rgb * exp(-abs(d - ring) * 4.5) * mix(0.25, 0.30 + 0.25 * noise(vec2(cos(angle), sin(angle)) * 3.0 + time * 0.6), outer);

            // Sparks that are being swallowed.
            for (int i = 0; i < 7; i++)
            {
                float n = float(i);
                float fall = fract(time * 0.22 + n * 0.143);
                float from = n * 2.4 + fall * fall * 7.0 + floor(time * 0.22 + n * 0.143) * 1.7;
                vec2 at = vec2(cos(from), sin(from)) * mix(data.y * 0.93, 0.1, fall * (0.4 + 0.6 * fall));
                float spark = length(p - at);
                color += mix(tint.rgb, vec3(1.0), 0.5) * (1.0 - smoothstep(0.018, 0.03 + pixel, spark) + exp(-spark * 22.0) * 0.45)
                    * smoothstep(0.0, 0.15, fall) * smoothstep(1.0, 0.8, fall);
            }
            color *= smoothstep(1.0, 0.85, length(uv));
            finalColor = vec4(color * gain, inside * (0.82 - 0.35 * arms * x));
        }
        """;

    /// <summary>A window to somewhere else. data: corners of the symbol, strength, a different number for every end.</summary>
    public const string Portal = Lines + Shaders.Noise + """
        float stars(vec2 p, float size)
        {
            vec2 cell = floor(p);
            float seed = hash(cell + floor(data.z * 10.0 + 0.5));
            vec2 at = vec2(fract(seed * 13.7), fract(seed * 71.3)) * 0.6 + 0.2;
            return step(0.7, seed) * (1.0 - smoothstep(size * 0.4, size, length(p - cell - at)));
        }
        void main()
        {
            const float ring = 0.8;
            // The white pair would outshine everything else.
            vec3 glow = tint.rgb * mix(1.0, 0.62, smoothstep(0.6, 0.9, tint.r));
            vec2 p = uv * 1.35;
            float d = length(p), angle = atan(p.y, p.x);
            float x = d / ring;
            float strong = data.y;
            float inside = 1.0 - smoothstep(ring - pixel, ring + pixel, d);

            // Looking through: stars that drift by, bent more towards the edge.
            float bend = 1.0 + 1.6 * x * x * x;
            vec2 view = p * bend;
            vec2 drift = vec2(time * 0.16, time * 0.07 + data.z);
            float sky = clouds(view * 1.6 + drift);
            vec3 color = glow * vec3(0.16, 0.24, 0.42) * (0.25 + 1.3 * sky * sky);
            color += vec3(0.85, 0.95, 1.0) * (stars(view * 4.0 + drift * 4.0, 0.16) * 0.75 + stars(view * 7.0 + drift * 5.0 + 3.0, 0.2) * 0.45);

            // The surface swirls at the edge, as if it were pulled tight.
            float turn = angle + x * 2.6 - time * 1.3;
            float swirl = clouds(vec2(cos(turn), sin(turn)) * 2.4 + vec2(x * 3.0 - time * 0.5, data.z));
            color += glow * pow(x, 3.0) * (0.25 + 1.3 * swirl * swirl) * 0.6;

            // The symbol: the same number of corners at both ends.
            float corner = 6.28319 / data.x;
            float a = mod(angle - time * 0.5 - 1.5708 + corner * 0.5, corner) - corner * 0.5;
            float side = d * cos(a) - 0.46 * cos(corner * 0.5);
            color += glow * (line(side, 0.028) * 1.0 + exp(-abs(side) * 14.0) * 0.35) + vec3(1.0) * line(side, 0.012) * 0.5;
            color *= inside;

            float flicker = noise(vec2(cos(angle), sin(angle)) * 4.0 + vec2(time * 1.1, data.z));
            float outer = max(0.0, d - ring);
            color += glow * line(d - ring, 0.05) + vec3(1.0) * line(d - ring, 0.02) * (0.35 + 0.6 * flicker);
            color += glow * step(ring, d) * exp(-outer * (15.0 - 9.0 * flicker)) * 0.55;
            color += glow * hair(d - ring - 0.16, 0.012) * 0.6 * step(0.35, fract(angle * data.x / 6.28319 + time * 0.25));
            color *= smoothstep(1.0, 0.85, length(uv)) * mix(0.3, 1.0, strong);
            finalColor = vec4(color * gain, inside * 0.94);
        }
        """;

    /// <summary>A black hole. data: the radius where the pull ends, and half the size of the square.</summary>
    public const string Well = Lines + Shaders.Noise + """
        void main()
        {
            float edge = data.x;
            float core = edge * 0.16;
            vec2 p = uv * data.y;
            float d = length(p), angle = atan(p.y, p.x);
            float x = d / edge;
            float inside = 1.0 - smoothstep(edge - pixel, edge + pixel, d);

            // Matter winds inwards, faster and hotter the closer it gets.
            float depth = log(max(x, 0.05));
            float turn = angle + depth * 2.9 + time * 0.55;
            vec2 around = vec2(cos(turn), sin(turn));
            float cloud = clouds(around * 2.0 + vec2(depth * 2.2 + time * 0.5, 5.0));
            float streaks = noise(around * 6.0 + vec2(depth * 7.0 + time * 1.5, 1.0));
            float arms = pow(0.5 + 0.5 * cos(turn * 2.0 + (cloud - 0.5) * 4.5), 1.8);
            float heat = smoothstep(0.85, 0.2, x);
            vec3 hot = mix(tint.rgb, vec3(0.93, 0.90, 1.0), heat * heat * 0.75);
            float matter = arms * (0.25 + 0.9 * cloud) * (0.35 + 0.65 * streaks);
            float side = 1.0 + 0.45 * cos(angle - 2.4); // the side that turns towards us is brighter
            vec3 color = hot * matter * (0.16 + 1.15 * heat * heat) * side;
            color += tint.rgb * 0.05 * (1.0 - x) + tint.rgb * exp((x - 1.0) * 9.0) * 0.12;

            // Light that circled the hole before it reached us, and the hole itself, where nothing gets out.
            float shadow = smoothstep(core * 1.02, core * 1.5, d);
            color *= shadow * inside;
            color += mix(tint.rgb, vec3(1.0), 0.65) * (line(d - core * 1.14, core * 0.03 + 0.008) * side * 0.85 + halo(d - core * 1.2, core * 0.28) * 0.25 * smoothstep(core, core * 1.15, d));

            float reach = floor(edge * 5.0 + 0.5); // rounded, because it arrives a tiny bit uneven
            float dash = smoothstep(0.2, 0.35, abs(fract(angle * reach / 6.28319 + time * 0.15) - 0.5) * 2.0);
            color += tint.rgb * (hair(d - edge, 0.03) * (0.55 + 0.6 * dash) + halo(d - edge, 0.12) * 0.2);
            float cover = inside * mix(0.18, 0.95, smoothstep(0.62, 0.17, x));
            finalColor = vec4(color * gain, cover);
        }
        """;

    /// <summary>From the magnet or repeller (uv.x = -1) to the ball. data: kind, length, half the width.</summary>
    public const string Beam = Lines + Shaders.Noise + """
        float arc(float along, float seed)
        {
            float slow = noise(vec2(along * 1.3 - time * 5.0, seed)) - 0.5;
            float fast = noise(vec2(along * 5.0 + time * 13.0, seed + 40.0)) - 0.5;
            return slow * 1.15 + fast * 0.36;
        }
        void main()
        {
            float s = uv.x * 0.5 + 0.5;
            float along = s * data.y, across = uv.y * data.z;
            float free = max(0.0, data.y - 0.95); // between the surfaces of the two
            float part = clamp((along - 0.55) / max(free, 0.1), 0.0, 1.0);
            vec3 color = vec3(0.0);
            if (data.x < 0.5)
            {
                float swell = sin(part * 3.14159);
                float pulse = 0.75 + 0.25 * sin(along * 3.0 + time * 16.0);
                color += tint.rgb * (halo(across, 0.05) * 0.8 + halo(across, 0.17) * 0.32) * pulse;
                color += vec3(0.85, 0.96, 1.0) * line(across, 0.02) * 0.85;
                for (int i = 0; i < 3; i++)
                {
                    float seed = float(i) * 17.0 + 3.0;
                    float away = across - arc(along, seed) * swell * 0.62;
                    float flash = 0.35 + 0.65 * noise(vec2(time * 7.0, seed));
                    color += (mix(tint.rgb, vec3(1.0), 0.45) * hair(away, 0.016) * 1.0 + tint.rgb * halo(away, 0.06) * 0.35) * flash;
                }
            }
            else
            {
                // Pressure waves running to the ball, wider the further they get.
                float width = mix(0.16, 0.42, part);
                float bow = along + abs(across) * 0.8;
                float wave = fract(bow / 0.75 - time * 7.0);
                float front = smoothstep(0.25, 0.9, wave) * (1.0 - smoothstep(0.93, 1.0, wave));
                float body = 1.0 - smoothstep(width * 0.75, width, abs(across));
                color += tint.rgb * front * body * 1.05 + vec3(1.0, 0.85, 0.95) * front * front * front * body * 0.35;
                color += tint.rgb * halo(across, 0.3) * 0.13;
            }
            color *= smoothstep(0.45, 0.65, along) * smoothstep(0.0, 0.1, data.y - along);
            finalColor = vec4(color * tint.a * gain, 0.0);
        }
        """;

    /// <summary>
    /// The trail and the flame of the nitro. data: kind, half the width, half the length. The alpha of the trail's tint
    /// is not see-through but how fresh that part is.
    /// </summary>
    public const string Fire = Lines + Shaders.Noise + """
        void main()
        {
            vec3 color = vec3(0.0);
            vec3 fuel = pow(tint.rgb, vec3(1.7)); // deeper, because the layers add up
            if (data.x < 0.5)
            {
                float fresh = tint.a, y = abs(uv.y);
                float flow = noise(place.xy * 2.6 + vec2(time * 0.9, -time * 1.3));
                float wisp = noise(place.xy * 7.0 + vec2(-time * 2.0, time * 1.6));
                float body = max(0.0, 1.0 - y * mix(2.6, 1.55, flow));
                float power = fresh * fresh * (0.45 + 0.75 * flow) + fresh * wisp * 0.2;
                color = fuel * body * power * 1.1;
                color += fuel * pow(1.0 - y, 2.0) * fresh * 0.16;
                color += mix(tint.rgb, vec3(1.0, 0.97, 0.9), 0.5) * max(0.0, 1.0 - y * 4.5) * fresh * fresh * fresh * 0.6;
            }
            else
            {
                float s = uv.x * 0.5 + 0.5; // from the ball to the tip
                float y = abs(uv.y) * data.y;
                float along = s * data.z * 2.0;
                float flicker = 0.9 + 0.1 * noise(vec2(time * 30.0, 2.0));
                float turbulence = clouds(vec2(along * 2.2 - time * 14.0, uv.y * 2.0 + time));
                // The plume, torn apart towards its tip.
                float width = data.y * (0.38 + 0.5 * sqrt(s)) * flicker;
                float soft = max(0.0, 1.0 - y / width);
                float torn = 1.0 - smoothstep(0.25 + 0.75 * turbulence, 0.6 + 0.75 * turbulence, s + 0.25 * (1.0 - soft));
                color += fuel * soft * torn * (0.25 + 0.8 * turbulence) * (1.0 - 0.6 * s);
                // Shock diamonds: the jet narrows and widens, and glows where it is narrow.
                float beat = fract(along * 1.55);
                float jet = 0.21 * (1.0 - s * 1.1) * (0.22 + 0.78 * (1.0 - abs(beat * 2.0 - 1.0)));
                float core = (1.0 - smoothstep(jet * 0.4, jet + pixel, y)) * step(s, 0.86);
                float spot = exp(-beat * 4.0) + exp((beat - 1.0) * 9.0) * 0.6;
                color += mix(tint.rgb, vec3(0.95, 1.0, 0.92), 0.15 + 0.65 * spot) * core * (0.25 + 0.75 * spot) * (1.0 - s);
            }
            finalColor = vec4(color * gain, 0.0);
        }
        """;

    /// <summary>
    /// The ball, the ghost and the ghost's dots. data: kind, half the size of the square, and for the ball the
    /// direction it flies in plus 10 while nitro is burning.
    /// </summary>
    public const string Ball = Lines + Shaders.Noise + """
        void main()
        {
            const float radius = 0.4;
            vec2 p = uv * data.y;
            float d = length(p);
            float x = d / radius;
            float inside = 1.0 - smoothstep(radius - pixel * 0.75, radius + pixel * 0.75, d);
            float z = sqrt(max(0.0, 1.0 - x * x)); // how far the surface bulges towards us
            if (data.x < 0.5)
            {
                float burning = step(5.0, data.z);
                float heading = data.z - 10.0 * burning;
                vec2 outward = p / max(d, 0.001);

                // Hot gas on a sphere: the pattern gets denser towards the edge, and warps itself.
                vec2 surface = p / radius / (0.55 + 0.75 * z);
                vec2 warp = vec2(clouds(surface * 1.7 + time * 0.55), clouds(surface * 1.7 + vec2(5.2, 1.3) - time * 0.45));
                float gas = clouds(surface * 1.9 + warp * 2.6 + time * 0.2);
                float veins = 1.0 - abs(gas * 2.0 - 1.0);
                veins = pow(veins, 5.0);
                vec3 dark = tint.rgb * vec3(0.50, 0.13, 0.05);
                vec3 color = mix(dark, tint.rgb * vec3(1.0, 0.76, 0.5), smoothstep(0.3, 0.66, gas));
                color += vec3(1.0, 0.5, 0.14) * veins * 0.75;
                color = mix(color, vec3(1.0, 0.93, 0.78), pow(z, 6.0) * (0.35 + 0.45 * gas));
                color += tint.rgb * pow(1.0 - z, 2.5) * 0.75 + vec3(1.0, 0.8, 0.55) * pow(1.0 - z, 7.0) * 0.6;
                color = mix(color, color * vec3(0.9, 1.0, 0.8) + vec3(0.02, 0.12, 0.05), burning * 0.5);

                color = mix(color, tint.rgb * vec3(0.42, 0.16, 0.05), step(gain, 0.9)); // the glow would wash out the surface

                // Flames leave the surface and die quickly, so the edge stays readable.
                float back = 0.5 - 0.5 * cos(atan(outward.y, outward.x) - heading);
                float reach = mix(0.17, 0.12 + 0.34 * back, burning);
                float lick = clouds(outward * 2.4 + vec2(-d * 3.0 + time * 1.4, time * 0.7));
                float high = max(0.0, d - radius) / reach;
                float corona = max(0.0, 1.0 - high / (0.35 + 1.5 * lick * lick));
                vec3 flame = mix(tint.rgb, vec3(0.47, 0.94, 0.55), burning * back);
                vec3 light = flame * (corona * corona * 0.6 + exp(-high * 2.2) * 0.22);
                light *= smoothstep(1.0, 0.8, length(uv));
                // Glow on top of orange turns it golden, like a coin, so the glow itself has to be redder.
                light *= mix(vec3(1.0), vec3(1.0, 0.5, 0.25), step(gain, 0.9) * (1.0 - burning * back));
                finalColor = vec4(mix(light, min(color, vec3(1.0)), inside) * gain, inside);
            }
            else if (data.x < 1.5)
            {
                // A hologram of the best run: hollow, striped and pale, so nobody takes it for the ball.
                float stripes = 0.55 + 0.45 * smoothstep(0.3, 0.7, abs(fract(p.y * 9.0 - time * 1.2) - 0.5) * 2.0);
                float sweep = halo(fract(p.y * 0.8 - time * 0.45) - 0.5, 0.07);
                float rim = pow(1.0 - z, 1.6);
                float light = inside * (0.16 + 0.8 * rim + 0.25 * sweep) * stripes;
                light += line(d - radius + 0.02, 0.018) * 0.7 + exp(-abs(d - radius) * 9.0) * 0.14 * smoothstep(1.0, 0.8, length(uv));
                finalColor = vec4(tint.rgb * light * gain, inside * 0.22) * tint.a;
            }
            else
            {
                float spot = 1.0 - smoothstep(data.y * 0.45 - pixel, data.y * 0.45 + pixel * 0.5, d);
                finalColor = vec4(tint.rgb * (spot * 0.75 + halo(d, data.y * 0.45) * 0.15) * gain, 0.0) * tint.a;
            }
        }
        """;
}

using System.Numerics;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>
/// The sky behind a world: clouds and stars, and one big thing in a corner. Everything that takes long to work out is
/// painted once into pictures, so that a frame costs little more than drawing those.
/// </summary>
public sealed class Backdrop
{
    // Positions in the sky: 0 is the middle, y goes up, and the height of the picture is 1.
    private const float Aspect = 16f / 9f;
    private const float Overlap = 1.05f; // a little larger than the screen, so there is room to move

    private static readonly int Rows = OperatingSystem.IsBrowser() ? 864 : 1152;

    // Mask is how much of a star is here. It is kept in the alpha channel, where the twinkling finds it.
    private const string Stars = """
        float mask = 0.0;
        vec3 starLayer(vec2 p, float cells, float rare, float size, float strength)
        {
            vec2 q = p * cells;
            vec2 cell = floor(q);
            float pick = hash(cell + cells);
            if (pick > rare) return vec3(0.0);
            vec2 at = 0.12 + 0.76 * vec2(hash(cell + 3.7), hash(cell + 9.1));
            float far = length(q - cell - at) / (cells * size);
            float bright = strength * (0.25 + 0.75 * pow(hash(cell + 5.3), 3.0));
            float glow = exp(-far * far) * bright;
            mask += glow;
            float heat = hash(cell + 1.9);
            vec3 color = heat < 0.5 ? mix(vec3(0.62, 0.74, 1.0), vec3(1.0), heat * 2.0) : mix(vec3(1.0), vec3(1.0, 0.80, 0.62), heat * 2.0 - 1.0);
            return color * glow;
        }
        vec3 glint(vec2 p, vec2 at, float size, vec3 color)
        {
            vec2 d = abs(p - at) / size;
            float far = length(d);
            float cross = exp(-d.x * 26.0 - d.y * 1.6) + exp(-d.y * 26.0 - d.x * 1.6);
            float light = exp(-far * far * 60.0) * 1.3 + 0.55 * cross + 0.10 * exp(-far * 3.0);
            mask += exp(-far * far * 40.0) + 0.4 * cross;
            return color * light;
        }
        vec3 stars(vec2 p, float dust)
        {
            // Stars gather where the clouds are, which is what makes them look far away.
            float crowd = 0.35 + 0.65 * smoothstep(0.35, 0.75, clouds(p * 2.3 + 40.0));
            // Turned, so that the rows of the layers don't line up.
            vec3 sum = starLayer(mat2(0.8, 0.6, -0.6, 0.8) * p, 130.0, 0.42 * crowd, 0.00075, 0.35);
            sum += starLayer(mat2(0.6, -0.8, 0.8, 0.6) * p + 3.1, 84.0, 0.40 * crowd, 0.00095, 0.55);
            sum += starLayer(p + 8.4, 40.0, 0.34, 0.0013, 0.85);
            sum += starLayer(p + 5.7, 15.0, 0.22, 0.0021, 1.1);
            return sum * dust;
        }

        """;

    private const string Paint = """
        varying vec2 fragTexCoord;
        uniform float world, aspect, size;
        uniform vec3 sky, first, second, sun;
        uniform vec2 feature;

        """ + Shaders.Noise + Stars + """
        // Clouds that were stirred: the place to look at is moved by other clouds first.
        vec4 stirred(vec2 p, float amount)
        {
            vec2 a = vec2(clouds(p + 1.7), clouds(p + vec2(5.2, 9.3)));
            vec2 b = vec2(clouds(p + amount * a + vec2(1.7, 9.2)), clouds(p + amount * a + vec2(8.3, 2.8)));
            return vec4(clouds(p + amount * b), a.x, b.x, b.y);
        }
        // Thin bright threads where the noise crosses its middle.
        float threads(vec2 p)
        {
            float sum = 0.0, part = 0.55;
            for (int i = 0; i < 4; i++)
            {
                float ridge = 1.0 - abs(2.0 * noise(p) - 1.0);
                sum += ridge * ridge * ridge * part;
                p = mat2(1.6, 1.2, -1.2, 1.6) * p + 3.1;
                part *= 0.52;
            }
            return sum;
        }

        // Small folds on the large clouds, which make them look enormous.
        float folds(vec2 p, vec2 warp)
        {
            return 0.55 + 0.95 * clouds(p * 7.0 + 3.5 * warp + 17.0) * (0.6 + 0.8 * clouds(p * 15.0 + 5.0 * warp));
        }

        vec3 orbit(vec2 p, out float dust)
        {
            // A river of clouds from the planet's corner to the opposite one.
            float along = dot(p, normalize(vec2(0.86, 0.5))), across = dot(p, normalize(vec2(-0.5, 0.86)));
            vec4 n = stirred(mat2(0.8, 0.6, -0.6, 0.8) * p * 1.7 + vec2(13.0, 6.0), 2.2);
            float river = exp(-pow((across - 0.10 + 0.35 * (n.y - 0.5)) * 2.4, 2.0));
            float body = smoothstep(0.30, 0.85, n.x) * (0.30 + 0.95 * river) * folds(p, n.zw);
            float thread = threads(p * 3.1 + 2.4 * vec2(n.z, n.w)) * smoothstep(0.35, 0.75, n.x);
            dust = 1.0 - 0.85 * smoothstep(0.50, 0.74, clouds(p * 3.4 + 2.6 * vec2(n.w, n.y) + 12.0)) * river;
            vec3 color = first * body * 1.15;
            color += second * pow(body, 2.0) * 1.1 * smoothstep(0.35, 0.7, n.z);
            color += mix(second, vec3(0.75, 0.95, 1.0), 0.45) * thread * body * 0.9;
            // Young stars light the clouds around them in the far corner.
            float nest = exp(-dot(p - vec2(0.72, 0.36), p - vec2(0.72, 0.36)) * 9.0);
            color += (second * 0.8 + vec3(0.04, 0.10, 0.18)) * nest * (0.10 + 1.1 * body);
            return sky * 0.75 + color * mix(0.25, 1.0, dust);
        }
        vec3 polarity(vec2 p, out float dust)
        {
            // Two gases that push against each other. The front between them is torn into threads.
            vec4 n = stirred(p * 1.8 + vec2(11.0, 4.0), 2.4);
            float side = dot(p, normalize(vec2(0.92, -0.42))) + 0.55 * (n.x - 0.5) + 0.28 * (n.z - 0.5) - 0.04;
            float copper = smoothstep(-0.10, 0.10, side);
            float front = exp(-side * side * 160.0), wide = exp(-side * side * 14.0);
            float body = smoothstep(0.28, 0.82, n.x) * folds(p, n.zw) * 1.1;
            float thread = threads(p * 3.3 + 2.2 * vec2(n.w, n.z));
            dust = 1.0 - 0.88 * smoothstep(0.50, 0.70, clouds(mat2(0.8, 0.6, -0.6, 0.8) * p * 3.0 + 3.0 * vec2(n.y, n.w) + 21.0)) * (1.0 - 0.5 * front);
            vec3 gas = mix(first * vec3(1.25, 0.8, 0.95), second, copper);
            vec3 color = gas * body * (0.55 + 0.7 * wide);
            color += gas * mix(vec3(1.3, 0.9, 1.0), vec3(1.45, 1.05, 0.8), copper) * thread * body * 1.6;
            color += mix(vec3(1.0, 0.36, 0.66), vec3(1.0, 0.62, 0.34), copper) * front * (0.10 + 2.6 * thread * thread + 0.8 * thread) * (0.45 + body);
            color += vec3(0.20, 0.05, 0.24) * 0.5 * smoothstep(0.4, 0.8, n.w) * (1.0 - copper);
            return sky * 0.75 + color * mix(0.18, 1.0, dust);
        }
        vec3 warp(vec2 p, out float dust)
        {
            // Everything winds around the hole, tighter the closer it is.
            vec2 d = p - feature;
            float far = length(d), turn = 0.55 / (far + 0.22);
            vec2 q = mat2(cos(turn), sin(turn), -sin(turn), cos(turn)) * d;
            vec4 n = stirred(q * vec2(1.5, 2.3) + vec2(7.0, 15.0), 2.0);
            float body = smoothstep(0.30, 0.84, n.x) * folds(q, n.zw) * 1.1;
            float thread = threads(q * vec2(2.4, 3.6) + 2.2 * vec2(n.z, n.w));
            float green = smoothstep(0.42, 0.66, clouds(q * 1.5 + 1.4 * n.zw + 31.0));
            dust = 1.0 - 0.85 * smoothstep(0.50, 0.72, clouds(q * vec2(2.4, 4.0) + 2.6 * n.yw + 5.0));
            vec3 color = mix(first, second * 0.85, green) * body * (0.75 + 0.9 * exp(-far * 2.2));
            color += mix(vec3(0.62, 0.45, 1.0), vec3(0.40, 1.0, 0.85), green) * thread * body * 0.55;
            color += first * 0.5 * exp(-far * far * 7.0);
            return sky * 0.75 + color * mix(0.2, 1.0, dust);
        }

        void main()
        {
            vec2 p = vec2((fragTexCoord.x - 0.5) * aspect, 0.5 - fragTexCoord.y);
            vec2 seen = p;
            float hole = 1.0, ring = 0.0;
            if (world > 2.5)
            {
                // Light passes the hole on a curve, so what is behind it appears pushed outwards, in arcs.
                vec2 d = p - feature;
                float far = length(d);
                float edge = size * 0.2175; // of the shadow, in a picture of the disk as large as this
                seen = feature + d * (1.0 - 3.0 * edge * edge / max(far * far, 0.0004));
                hole = smoothstep(edge * 0.99, edge * 1.012, far);
                ring = exp(-pow((far - edge * 1.035) * 520.0, 2.0)) + 0.35 * exp(-abs(far - edge * 1.035) * 60.0) * hole;
            }
            float dust;
            vec3 color;
            if (world < 1.5) color = orbit(seen, dust);
            else if (world < 2.5) color = polarity(seen, dust);
            else color = warp(seen, dust);

            // The level is played in the middle, so it stays dark and calm there.
            float edge = smoothstep(0.55, 1.20, length(p / vec2(0.80, 0.50)));
            color *= world < 1.5 ? 1.6 : 1.3;
            color *= mix(0.27, 1.0, edge);
            color += stars(seen, dust) * mix(0.30, 1.0, edge);
            if (world < 1.5)
            {
                color += glint(p, vec2(0.66, 0.40), 0.055, vec3(0.80, 0.93, 1.0));
                color += glint(p, vec2(0.80, 0.27), 0.032, vec3(0.70, 0.88, 1.0));
                color += glint(p, vec2(-0.40, 0.45), 0.026, vec3(1.0, 0.90, 0.78));
            }
            else if (world < 2.5)
            {
                color += glint(p, vec2(-0.77, 0.20), 0.036, vec3(1.0, 0.78, 0.90));
                color += glint(p, vec2(-0.62, -0.42), 0.050, vec3(1.0, 0.72, 0.86));
                color += glint(p, vec2(0.80, -0.36), 0.030, vec3(1.0, 0.86, 0.72));
            }
            else
            {
                color += glint(p, vec2(0.74, -0.36), 0.050, vec3(0.80, 0.86, 1.0));
                color += glint(p, vec2(0.80, 0.22), 0.028, vec3(0.74, 1.0, 0.93));
            }
            color = color * hole + ring * vec3(0.92, 0.86, 1.0);
            // Soft at the top instead of cut off, and with a little grain, because dark gradients show steps otherwise.
            color = 1.0 - exp(-color * 1.25);
            color += (hash(fragTexCoord * 1733.0) + hash(fragTexCoord * 1319.0 + 7.0) - 1.0) / 200.0;
            finalColor = vec4(color, clamp(mask, 0.0, 1.0) * hole);
        }
        """;

    // World 1: the surface of the planet. World 2: just noise. Both repeat sideways.
    private const string PaintStrip = """
        varying vec2 fragTexCoord;
        uniform float world;

        """ + Shaders.Noise + """
        vec4 strip(vec2 p)
        {
            if (world > 1.5) return vec4(clouds(p * vec2(18.0, 6.0)), clouds(p * vec2(40.0, 9.0) + 30.0), clouds(p * vec2(8.0, 14.0) + 60.0), 1.0);
            float lat = p.y - 0.5;
            // Winds blow in opposite directions next to each other and roll up the clouds between them.
            vec2 q = vec2(p.x * 9.0 + 1.4 * sin(lat * 34.0), p.y * 9.0);
            vec2 a = vec2(clouds(q), clouds(q + 5.2));
            float curl = clouds(q * vec2(1.0, 2.2) + 2.6 * a);
            float bands = clouds(vec2(3.0 + 0.7 * a.x, p.y * 17.0 + 1.5 * (curl - 0.5)));
            float fine = clouds(vec2(p.x * 26.0 + 5.0 * a.y, p.y * 80.0 + 7.0 * curl));
            vec2 d = (p - vec2(0.36, 0.63)) * vec2(11.0, 21.0);
            float far = length(d) + 0.25 * (a.x - 0.5), storm = exp(-far * far * 1.4);
            fine = mix(fine, 0.5 + 0.5 * sin(far * 13.0 + atan(d.y, d.x)), storm * 0.7);
            return vec4(mix(bands, 0.78, storm * 0.8), curl, fine, 1.0);
        }
        void main()
        {
            // The last part fades into what comes before the first, so that the ends fit together.
            vec2 p = fragTexCoord;
            finalColor = mix(strip(p), strip(p - vec2(1.0, 0.0)), smoothstep(0.8, 1.0, p.x));
        }
        """;

    // World 3: where each ray of light ends up on the disk around the hole. It follows the rays through bent space, which
    // is why the far side of the disk appears above and below the hole. Direction in red and green, distance in blue.
    // The gas is thin, so the left half has the first place where a ray crosses the plane of the disk, and the right half
    // the second. Places beside the disk count too, because then neighbouring pixels never jump between the two.
    private const string PaintDisk = """
        varying vec2 fragTexCoord;
        void main()
        {
            float half2 = step(0.5, fragTexCoord.x);
            vec3 at = vec3((fragTexCoord.x * 2.0 - half2 - 0.5) * 24.0, (0.5 - fragTexCoord.y) * 24.0, -24.0);
            vec3 way = vec3(0.0, 0.0, 1.0);
            // Seen from slightly above, and tilted sideways.
            float s = sin(0.36), c = cos(0.36);
            at.xy = mat2(c, -s, s, c) * at.xy;
            s = sin(0.17); c = cos(0.17);
            at.yz = mat2(c, s, -s, c) * at.yz;
            way.yz = mat2(c, s, -s, c) * way.yz;
            vec3 turning = cross(at, way);
            float spin = dot(turning, turning);
            vec4 found = vec4(0.5, 0.5, 1.0, 0.0);
            // A ray that starts below the plane has crossed it before the picture begins.
            float missing = at.y < 0.0 ? half2 - 1.0 : half2;
            for (int i = 0; i < 420; i++)
            {
                float r = length(at);
                if (r < 1.0) found.z = 0.0;
                if (r < 1.0 || r > 40.0 || missing < -0.5) break;
                float pace = clamp(r * 0.045, 0.02, 0.6);
                way += -1.5 * spin * at / (r * r * r * r * r) * pace;
                vec3 next = at + way * pace;
                if (at.y * next.y < 0.0)
                {
                    vec3 hit = mix(at, next, at.y / (at.y - next.y));
                    if (missing < 0.5)
                    {
                        float far = length(hit.xz);
                        found = vec4(0.5 + 0.5 * hit.xz / far, clamp((far - 2.5) / 8.5, 0.0, 1.0), 1.0);
                        break;
                    }
                    missing -= 1.0;
                }
                at = next;
            }
            finalColor = found;
        }
        """;

    private const string DrawSky = """
        varying vec2 fragTexCoord;
        uniform sampler2D texture0;
        uniform float time;
        void main()
        {
            vec4 here = texture2D(texture0, fragTexCoord);
            // Neighbouring stars must not blink together, and a wave that drifts over the sky is enough for that.
            float twinkle = sin(time * 1.7 + fragTexCoord.x * 91.0) * sin(time * 1.1 + fragTexCoord.y * 73.0 + fragTexCoord.x * 37.0);
            finalColor = vec4(here.rgb * (1.0 + here.a * (0.12 + 0.42 * twinkle)), 1.0);
        }
        """;

    private const string DrawPlanet = """
        varying vec2 fragTexCoord;
        uniform sampler2D texture0;
        uniform float time, pixel;
        uniform vec3 first, second, sun, light;
        vec2 turned(vec2 v, float a) { return vec2(cos(a) * v.x + sin(a) * v.y, cos(a) * v.y - sin(a) * v.x); }
        void main()
        {
            vec2 p = (fragTexCoord * 2.0 - 1.0) * vec2(2.5, -2.5);
            vec2 q = turned(p, 0.24); // along the rings
            float d = length(p);
            vec3 color = vec3(0.0);
            float cover = 0.0;
            float squash = 0.17;
            if (d < 1.0 + pixel)
            {
                vec3 n = vec3(q, sqrt(max(0.0, 1.0 - d * d)));
                // The same tilt towards us as the rings have.
                float up = asin(squash);
                vec3 m = vec3(n.x, cos(up) * n.y + sin(up) * n.z, cos(up) * n.z - sin(up) * n.y);
                float lon = atan(m.x, m.z) / 6.2832, lat = asin(clamp(m.y, -1.0, 1.0)) / 3.1416;
                vec4 map = texture2D(texture0, vec2(lon * 0.5 + 0.40 + time * 0.0009, 0.5 - lat));
                vec3 surface = mix(first * 0.55, second * 1.05, smoothstep(0.30, 0.62, map.x));
                surface = mix(surface, vec3(0.74, 0.90, 0.96), 0.85 * smoothstep(0.52, 0.78, map.x));
                surface = mix(surface, first * 0.8, 0.55 * smoothstep(0.50, 0.70, map.y));
                surface *= 0.70 + 0.62 * map.z;
                vec3 way = vec3(turned(sun.xy, 0.24), sun.z);
                float lit = dot(n, way);
                float day = smoothstep(0.0, 1.0, lit);
                // The rings lie in the plane m.y = 0 and throw a thin shadow.
                vec3 sunIn = vec3(way.x, cos(up) * way.y + sin(up) * way.z, cos(up) * way.z - sin(up) * way.y);
                float travel = -m.y / sunIn.y;
                float shade = travel > 0.0 ? length((m + sunIn * travel).xz) : 0.0;
                day *= 1.0 - 0.6 * smoothstep(1.32, 1.42, shade) * (1.0 - smoothstep(2.05, 2.2, shade));
                float rim = pow(1.0 - n.z, 3.0);
                color = surface * light * day * 0.95 + second * 0.012;
                color += (second * 0.8 + vec3(0.15, 0.32, 0.5)) * rim * smoothstep(-0.35, 0.7, lit) * 1.25;
                cover = 1.0 - smoothstep(1.0 - pixel, 1.0 + pixel, d);
                color *= cover;
            }
            // Air that glows beyond the edge, on the side of the sun only.
            float air = exp(-max(d - 1.0, 0.0) * 15.0) * 0.55 + exp(-max(d - 1.0, 0.0) * 3.6) * 0.16;
            float facing = smoothstep(-0.5, 0.9, dot(p / max(d, 0.001), normalize(sun.xy)));
            color += (1.0 - cover) * (second * 0.9 + vec3(0.06, 0.20, 0.36)) * air * facing;

            float r = length(vec2(q.x, q.y / squash));
            float ring = smoothstep(1.32, 1.36, r) * (1.0 - smoothstep(2.12, 2.20, r));
            if (ring > 0.0)
            {
                float groove = texture2D(texture0, vec2(0.25, r * 0.55)).x * 0.65 + texture2D(texture0, vec2(0.6, r * 0.9)).x * 0.35;
                float band = smoothstep(0.32, 0.62, groove) * (0.35 + 0.65 * smoothstep(1.32, 1.62, r));
                band *= 1.0 - 0.92 * smoothstep(0.035, 0.018, abs(r - 1.93)); // a gap, like Saturn's
                bool behind = q.y > 0.0;
                float shown = ring * band * (behind ? 1.0 - cover : 1.0) * 0.72;
                // The planet's shadow lies across the rings on the side away from the sun.
                vec3 way = vec3(turned(sun.xy, 0.24), sun.z);
                vec3 place = vec3(q.x, q.y, -q.y / squash * sqrt(1.0 - squash * squash));
                float along = dot(place, way);
                float beside = length(place - way * along);
                float shade = along < 0.0 ? smoothstep(0.94, 1.04, beside) : 1.0;
                vec3 ice = mix(second, vec3(0.66, 0.84, 1.0), 0.70) * light * (0.05 + 0.62 * shade);
                // Less where the level is played.
                ice *= 1.0 - 0.75 * smoothstep(0.9, 1.9, q.x);
                color = color * (1.0 - shown) + ice * shown;
                // Mostly light: a dark ring in front of the clouds would look like dirt.
                cover = max(cover, 0.35 * shown);
            }
            finalColor = vec4(color, cover);
        }
        """;

    private const string DrawStar = """
        varying vec2 fragTexCoord;
        uniform sampler2D texture0;
        uniform float time, pixel;
        uniform vec3 first, second, sun, light;
        void main()
        {
            vec2 p = (fragTexCoord * 2.0 - 1.0) * vec2(1.0, -1.0);
            // Along the axis of the magnet, and across it.
            vec2 axis = vec2(-0.56, 0.83);
            vec2 q = vec2(dot(p, vec2(axis.y, -axis.x)), dot(p, axis));
            float r = max(length(q), 0.0005);
            float across = q.x * q.x / (r * r);
            float fade = 1.0 - smoothstep(0.45, 1.0, r);

            // Along a field line of a magnet, r / across is the same everywhere.
            float line = r / max(across, 0.0005);
            float step1 = log(line / 0.12) * 2.6;
            float which = floor(step1 + 0.5);
            float gap = abs(step1 - which);
            // How fast the value changes from place to place, to keep every line equally thin.
            float slope = 2.6 / r * sqrt(1.0 + 4.0 * (1.0 - across) / max(across, 0.002));
            float off = gap / slope;
            float flow = texture2D(texture0, vec2(atan(q.y, abs(q.x)) * 0.16 + time * 0.012 * (mod(which, 2.0) * 2.0 - 1.0), which * 0.171)).x;
            float strong = smoothstep(0.34, 0.68, flow);
            // Only the lines that close within the picture. The others would run through the level.
            float closed = smoothstep(-2.6, -1.4, step1) * (1.0 - smoothstep(2.4, 4.4, step1));
            float threadLight = (exp(-off * off * 60000.0) + 0.35 * exp(-off * 95.0)) * (0.25 + 1.2 * strong);
            vec3 pole = mix(vec3(1.0, 0.40, 0.74), vec3(1.0, 0.62, 0.34), smoothstep(-0.25, 0.25, q.y));
            vec3 color = pole * threadLight * closed * fade * 0.75 * smoothstep(0.03, 0.10, r);

            // Curtains of light hanging between the lines.
            float veil = texture2D(texture0, vec2(line * 0.22, 0.3 + 0.1 * sin(time * 0.05))).y * texture2D(texture0, vec2(r * 0.6 - time * 0.01, 0.7)).x;
            color += pole * veil * 0.55 * closed * fade * exp(-r * 1.6) * smoothstep(0.04, 0.35, across);

            // The jets leave along the axis, where no line closes.
            float high = abs(q.y);
            float width = 0.008 + 0.085 * high;
            float knots = texture2D(texture0, vec2(high * 0.55 - time * 0.035, 0.5 + q.x * 1.2)).x;
            float beam = exp(-q.x * q.x / (width * width)) * smoothstep(0.0, 0.06, high) * exp(-high * 2.1);
            float heart = exp(-q.x * q.x / (width * width * 0.07)) * exp(-high * 3.2);
            color += mix(pole, vec3(1.0, 0.86, 0.90), 0.35) * beam * (0.20 + 1.25 * smoothstep(0.32, 0.72, knots)) * fade;
            color += vec3(1.0, 0.90, 0.94) * heart * 0.55 * fade;

            float pulse = 0.93 + 0.07 * sin(time * 2.3);
            color += vec3(1.0, 0.93, 0.96) * (1.0 - smoothstep(0.034 - pixel, 0.034 + pixel, r));
            color += vec3(1.0, 0.62, 0.78) * (exp(-r * 34.0) * 1.1 + exp(-r * 9.0) * 0.34 * pulse) * fade;
            vec2 ray = abs(p);
            color += vec3(1.0, 0.80, 0.88) * (exp(-ray.y * 260.0 - ray.x * 7.0) + exp(-ray.x * 260.0 - ray.y * 7.0)) * 0.5 * fade * pulse;
            finalColor = vec4(1.0 - exp(-color * 1.15), 0.0);
        }
        """;

    private const string DrawDisk = """
        varying vec2 fragTexCoord;
        uniform sampler2D texture0, texture1;
        uniform float time;
        uniform vec3 first, second;
        vec4 gasAt(vec4 map)
        {
            vec2 way = map.xy * 2.0 - 1.0;
            float far = map.z;
            float around = atan(way.y, way.x) / 6.2832;
            // The inside overtakes the outside. Two copies take turns, so the streaks never wind up endlessly.
            float speed = 0.05 / (0.25 + far);
            float a = fract(time * 0.05), b = fract(time * 0.05 + 0.5);
            float gasA = texture2D(texture1, vec2(around - a * speed * 4.0, far * 0.9 + 0.13)).x;
            float gasB = texture2D(texture1, vec2(around - b * speed * 4.0 + 0.37, far * 0.9 + 0.13)).x;
            float gas = mix(gasA, gasB, abs(a * 2.0 - 1.0));
            float fine = texture2D(texture1, vec2(around - time * 0.006, far * 2.6)).z;
            float density = smoothstep(0.28, 0.74, gas) * (0.45 + 0.9 * fine);
            float shape = smoothstep(0.0, 0.05, far) * pow(1.0 - far, 1.5);
            // The side that comes towards us is brighter.
            float beaming = 0.40 + 0.95 * smoothstep(-1.0, 1.0, -way.x);
            vec3 hot = mix(vec3(1.5, 1.32, 1.7), vec3(0.76, 0.52, 1.1), smoothstep(0.03, 0.28, far));
            hot = mix(hot, second * 1.5 + vec3(0.05, 0.16, 0.18), smoothstep(0.30, 0.85, far));
            vec3 color = hot * shape * (0.25 + 1.7 * density) * beaming * 1.5;
            float cover = map.a * clamp(shape * (0.35 + 1.6 * density), 0.0, 1.0);
            return vec4((1.0 - exp(-color * 1.3)) * map.a, cover);
        }
        void main()
        {
            vec2 left = vec2(clamp(fragTexCoord.x * 0.5, 0.0, 0.499), fragTexCoord.y);
            vec4 near = gasAt(texture2D(texture0, left)), far = gasAt(texture2D(texture0, left + vec2(0.5, 0.0)));
            finalColor = near + far * (1.0 - near.a);
        }
        """;

    /// <summary>The big thing in the corner: how it is drawn, where, and how large.</summary>
    private readonly record struct Feature(string Shader, Vector2 At, float HalfSize, float Closeness);

    private static readonly Feature[] Features =
    [
        new(DrawPlanet, new(-0.86f, -0.46f), 1.05f, 1.6f),
        new(DrawStar, new(0.70f, 0.27f), 0.62f, 1f),
        // It belongs to the stars that are bent around it, so it has to move with them.
        new(DrawDisk, new(-0.635f, 0.215f), 0.36f, 1f),
    ];

    private int _world;
    private RenderTexture2D _sky, _strip, _disk;
    private Shader _drawSky, _drawFeature;

    /// <summary>The painted sky, also used for reflections on metal. Its alpha channel marks the stars.</summary>
    public Texture2D Picture => _sky.Texture;

    /// <summary>Paints the sky of a world. Does nothing if it is already there.</summary>
    /// <param name="world">Counted from 1.</param>
    public void Show(int world)
    {
        world = Math.Clamp(world, 1, Features.Length);
        if (world == _world) return;
        Theme theme = Theme.For(world);
        Feature feature = Features[world - 1];

        if (_world == 0)
        {
            _sky = Create((int)(Rows * Aspect), Rows, TextureWrap.Clamp);
            _strip = Create(1024, 512, TextureWrap.Repeat);
            _drawSky = Shaders.Load(null, DrawSky);
        }
        else
        {
            Raylib.UnloadShader(_drawFeature);
        }
        _world = world;

        Shader paint = Shaders.Load(null, Paint);
        SetColors(paint, theme);
        Shaders.Set(paint, "sky", Shaders.Rgb(theme.Sky));
        Shaders.Set(paint, "world", (float)world);
        Shaders.Set(paint, "aspect", Aspect);
        Shaders.Set(paint, "feature", feature.At);
        Shaders.Set(paint, "size", feature.HalfSize);
        PaintInto(_sky, paint);

        Shader strip = Shaders.Load(null, PaintStrip);
        Shaders.Set(strip, "world", (float)world);
        PaintInto(_strip, strip);

        if (world == 3 && _disk.Id == 0)
        {
            _disk = Create(1536, 768, TextureWrap.Clamp);
            PaintInto(_disk, Shaders.Load(null, PaintDisk));
        }

        _drawFeature = Shaders.Load(null, feature.Shader);
        SetColors(_drawFeature, theme);
        Shaders.Set(_drawFeature, "light", Shaders.Rgb(theme.Light));
        Shaders.Set(_drawFeature, "sun", theme.LightDirection);
    }

    /// <summary>Fills the current target. Call outside of 3D mode, before anything else is drawn.</summary>
    /// <param name="size">Of the target in pixels.</param>
    /// <param name="shift">Where the ball is, from -1 to 1 in both directions. The sky moves a little against it.</param>
    public void Draw(Vector2 size, Vector2 shift, float time)
    {
        // Pixels per unit. The sky covers the whole target, and what sticks out is cut off.
        float scale = MathF.Max(size.X / Aspect, size.Y) * Overlap;
        Vector2 ball = Vector2.Clamp(shift, -Vector2.One, Vector2.One) * new Vector2(-0.012f, 0.012f) * scale;
        shift = ball;
        Feature feature = Features[_world - 1];
        // In a narrow window more is cut off on the empty side than on the other.
        shift.X -= MathF.Sign(feature.At.X) * 0.8f * MathF.Max(0f, Aspect * scale / Overlap - size.X) / 2;

        Shaders.Set(_drawSky, "time", time);
        Raylib.BeginShaderMode(_drawSky);
        var whole = new Vector2(Aspect, 1) * scale;
        Fill(_sky.Texture, size / 2 + shift - whole / 2, whole);
        Raylib.EndShaderMode();

        Vector2 middle = size / 2 + new Vector2(feature.At.X, -feature.At.Y) * scale + shift + ball * (feature.Closeness - 1f);
        float half = feature.HalfSize * scale;
        Shaders.Set(_drawFeature, "time", time);
        Shaders.Set(_drawFeature, "pixel", (_world == 1 ? 2.5f : 1f) / half); // in the units of each shader
        Raylib.BeginBlendMode(BlendMode.AlphaPremultiply);
        Raylib.BeginShaderMode(_drawFeature);
        if (_world == 3) Raylib.SetShaderValueTexture(_drawFeature, Raylib.GetShaderLocation(_drawFeature, "texture1"), _strip.Texture);
        Fill((_world == 3 ? _disk : _strip).Texture, middle - new Vector2(half), new Vector2(half * 2), upright: _world == 3);
        Raylib.EndShaderMode();
        Raylib.EndBlendMode();
    }

    public void Unload()
    {
        if (_world == 0) return;
        Raylib.UnloadRenderTexture(_sky);
        Raylib.UnloadRenderTexture(_strip);
        if (_disk.Id != 0) Raylib.UnloadRenderTexture(_disk);
        Raylib.UnloadShader(_drawSky);
        Raylib.UnloadShader(_drawFeature);
        _world = 0;
    }

    private static void SetColors(Shader shader, Theme theme)
    {
        Shaders.Set(shader, "first", Shaders.Rgb(theme.NebulaA));
        Shaders.Set(shader, "second", Shaders.Rgb(theme.NebulaB));
    }

    private static RenderTexture2D Create(int width, int height, TextureWrap wrap)
    {
        RenderTexture2D target = Raylib.LoadRenderTexture(width, height);
        Raylib.SetTextureFilter(target.Texture, TextureFilter.Bilinear);
        Raylib.SetTextureWrap(target.Texture, wrap); // browsers can only repeat pictures whose sides are powers of two
        return target;
    }

    /// <summary>Runs a shader over a whole picture and throws it away.</summary>
    private static void PaintInto(RenderTexture2D target, Shader shader)
    {
        Raylib.BeginTextureMode(target);
        Rlgl.DisableColorBlend(); // the alpha channel holds numbers here and must arrive unchanged
        Raylib.BeginShaderMode(shader);
        var blank = new Texture2D { Id = Rlgl.GetTextureIdDefault(), Width = 1, Height = 1, Mipmaps = 1, Format = PixelFormat.UncompressedR8G8B8A8 };
        Raylib.DrawTexturePro(blank, new Rectangle(0, 0, 1, 1), new Rectangle(0, 0, target.Texture.Width, target.Texture.Height), Vector2.Zero, 0, Color.White);
        Raylib.EndShaderMode();
        Rlgl.EnableColorBlend();
        Raylib.EndTextureMode();
        Raylib.UnloadShader(shader);
    }

    // Pictures that were drawn into are stored upside down.
    private static void Fill(Texture2D picture, Vector2 corner, Vector2 size, bool upright = true) =>
        Raylib.DrawTexturePro(picture, new Rectangle(0, 0, picture.Width, upright ? -picture.Height : picture.Height), new Rectangle(corner, size), Vector2.Zero, 0, Color.White);
}

namespace VerletCore
{
    // Programmen som körs på grafikkortet, i GLSL. De räknar på samma sätt som Scene3DRenderer, som har samma namn på funktionerna,
    // så att bilden blir likadan. Bilden ritas med den översta raden först och vänds när den visas.
    internal sealed partial class Scene3DGpuRenderer
    {
        /// <summary>En rektangel runt varje form. Formen skickas vidare till pixlarna, som räknar ut var ytan är.</summary>
        private const string ShapeVertex = """
            #version 330
            layout(location = 0) in vec4 iA;      // mitten eller den ena änden, och radien där
            layout(location = 1) in vec4 iB;      // den andra änden och radien där; för en skål rutornas storlek i x
            layout(location = 2) in vec4 iColor;  // färgen, och 1 om formen är en cylinder eller 2 om den är en triangel, som har sina hörn i iA, iB och iFront
            layout(location = 3) in vec4 iFront;  // texturens läge: mitten på en cylinder, eller hur ett klot är vridet, och antalet upprepningar
            layout(location = 4) in vec4 iRight;  // texturens högra sida på en cylinder, och 1 om formen är markerad
            layout(location = 5) in vec4 iFlags;  // 1 med textur, 1 med rutnät, 1 om den kastar skugga, och formens nummer
            uniform mat3 uAxes;                   // vridningen till ljuset i skuggkartan
            uniform vec3 uView;                   // origo i pixlar, och pixlar per meter
            uniform vec2 uSize;
            uniform int uOnlyShadows;
            flat out vec4 A, B, color, front, right, flags;
            void main()
            {
                A = vec4(uAxes * iA.xyz, iA.w);
                B = vec4(uAxes * iB.xyz, iB.w);
                color = iColor; front = iFront; right = iRight; flags = iFlags;
                bool flatShape = iColor.w > 1.5;
                if (flatShape) front.xyz = uAxes * iFront.xyz;
                vec2 a = vec2(uView.x + A.x * uView.z, uView.y - A.y * uView.z);
                vec2 b = iColor.w > 0.5 ? vec2(uView.x + B.x * uView.z, uView.y - B.y * uView.z) : a;
                float ra = A.w * uView.z, rb = iColor.w > 0.5 ? B.w * uView.z : ra;
                vec2 lowest = min(a - ra, b - rb), highest = max(a + ra, b + rb);
                if (flatShape)
                {
                    vec2 c = vec2(uView.x + front.x * uView.z, uView.y - front.y * uView.z);
                    lowest = min(lowest, c);
                    highest = max(highest, c);
                }
                vec2 low = clamp(lowest - 1.0, vec2(-1.0), uSize + 1.0);
                vec2 high = clamp(highest + 1.0, vec2(-1.0), uSize + 1.0);
                vec2 at = mix(low, high, vec2(gl_VertexID & 1, gl_VertexID >> 1));
                gl_Position = uOnlyShadows == 1 && iFlags.z < 0.5 ? vec4(2.0, 2.0, 2.0, 1.0) : vec4(at / uSize * 2.0 - 1.0, 0.0, 1.0);
            }
            """;

        /// <summary>Var strålen längs z genom pixeln träffar formen. Används både för bilden och för skuggkartan.</summary>
        private const string Hit = """
            #version 330
            flat in vec4 A, B, color, front, right, flags;
            uniform vec3 uView;
            uniform vec2 uDepth; // djupet närmast betraktaren, och hur långt det är till det bortersta

            // Var i en triangel punkten är, som FlatTriangle: at är vikterna för b och c, och slope hur de ändras per meter i x och y.
            bool triangle(vec2 p, vec3 a, vec3 b, vec3 c, out vec2 at, out vec4 slope, out vec3 normal, out float z)
            {
                vec3 e = b - a, f = c - a, n = cross(e, f);
                float size = length(n);
                at = vec2(0.0); slope = vec4(0.0); normal = vec3(0.0, 0.0, 1.0); z = -1e30;
                if (!(abs(n.z) > 1e-5 * size)) return false;
                slope = vec4(f.y, -e.y, -f.x, e.x) / n.z;
                normal = n / (n.z < 0.0 ? -size : size);
                vec2 d = p - a.xy;
                at = slope.xy * d.x + slope.zw * d.y;
                z = a.z + at.x * e.z + at.y * f.z;
                return at.x >= -1e-5 && at.y >= -1e-5 && at.x + at.y <= 1.00001;
            }

            // Djupet på en triangel. place är läget i bilden, från 0 till 1: A är (0.5, 0), B (1, 1) och C (0, 1). change är hur det ändras per meter i x och y.
            float triangleAt(vec2 pixel, out vec2 place, out vec4 change, out vec3 normal)
            {
                vec2 p = vec2(pixel.x - uView.x, uView.y - pixel.y) / uView.z, at;
                vec4 s;
                float z;
                if (!triangle(p, A.xyz, B.xyz, front.xyz, at, s, normal, z)) discard;
                place = vec2(0.5 + (at.x - at.y) * 0.5, at.x + at.y);
                change = vec4((s.x - s.y) * 0.5, s.x + s.y, (s.z - s.w) * 0.5, s.z + s.w);
                return z;
            }

            float hit(vec2 pixel)
            {
                if (color.w > 1.5)
                {
                    vec2 place;
                    vec4 change;
                    vec3 normal;
                    return triangleAt(pixel, place, change, normal);
                }
                vec2 d = vec2(pixel.x - (uView.x + A.x * uView.z), (uView.y - A.y * uView.z) - pixel.y);
                if (color.w < 0.5)
                {
                    float radius = A.w * uView.z, inside = radius * radius - dot(d, d);
                    if (inside < 0.0) discard;
                    return A.z + sqrt(inside) / uView.z;
                }
                // En kon med spetsvinkeln av skillnaden i radie, räknad från den punkt på axeln som är närmast pixeln, så att talen är
                // små och en lång och tunn tråd inte blir prickig.
                d /= uView.z;
                vec3 axis = B.xyz - A.xyz;
                float len = length(axis);
                vec3 u = axis / len;
                float k = (B.w - A.w) / len, k1 = 1.0 + k * k, a = 1.0 - k1 * u.z * u.z;
                if (a < 1e-5) discard; // rakt mot betraktaren: då döljs den av klotet i änden
                float flatness = dot(u.xy, u.xy);
                float start = flatness > 1e-9 ? clamp(dot(d, u.xy) / flatness, 0.0, len) : 0.0;
                d -= u.xy * start;
                float radius = A.w + k * start, along = dot(d, u.xy);
                float b = -(along * u.z * k1 + radius * k * u.z);
                float c = dot(d, d) - along * along * k1 - 2.0 * radius * k * along - radius * radius;
                float root = b * b - a * c;
                if (root < 0.0) discard;
                float t = (-b + sqrt(root)) / a, h = start + along + t * u.z;
                if (h < 0.0 || h > len) discard;
                return A.z + start * u.z + t;
            }
            float depthOf(float z) { return (uDepth.x - z) / uDepth.y; }
            """;

        private const string ShadowPixel = Hit + """

            void main() { gl_FragDepth = depthOf(hit(gl_FragCoord.xy)); }
            """;

        /// <summary>Ljus, skugga, texturer och rutnät, som i Scene3DRenderer.</summary>
        private const string Surface = Hit + """

            uniform mat3 uToScene;          // från skärmens axlar till scenens
            uniform vec3 uLight, uUp, uGridColor;
            uniform float uHalf;            // halva rutnätslinjens bredd, i pixlar
            uniform int uShadowOn;
            uniform vec3 uShadowX, uShadowY, uShadowView; // skuggkartans axlar, dess origo och punkter per meter
            uniform float uShadowBias;
            uniform vec2 uShadowDepth;
            uniform sampler2D uShadow, uTexture;
            const float Pi = 3.14159265358979;
            const int ShadowSize = 1024;

            float lightAt(vec3 p, vec3 normal)
            {
                if (uShadowOn == 0) return 1.0;
                p += normal * uShadowBias;
                vec2 at = vec2(uShadowView.x + dot(p, uShadowX) * uShadowView.z, uShadowView.y - dot(p, uShadowY) * uShadowView.z);
                if (!(at.x >= 2.0 && at.y >= 2.0 && at.x < float(ShadowSize - 2) && at.y < float(ShadowSize - 2))) return 1.0;
                float z = dot(p, uLight) + uShadowBias;
                float lit = 0.0;
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        float d = texelFetch(uShadow, ivec2(at) + ivec2(i, j), 0).r;
                        if (d >= 1.0 || uShadowDepth.x - d * uShadowDepth.y <= z) lit += 1.0;
                    }
                return lit / 9.0;
            }

            // Texturens färg. dense är hur många av bildens pixlar som ryms i en pixel på skärmen.
            vec3 textureAt(vec2 at, float dense)
            {
                float level = dense > 1.0 ? floor(log2(dense) + 0.5) : 0.0;
                return textureLod(uTexture, at, level).rgb;
            }

            // En riktning i scenen räknad i klotets egna axlar: front och right är dess x- och z-axel, se Scene3DShapes.Axes.
            vec3 own(vec3 n) { return vec3(dot(n, front.xyz), dot(n, cross(right.xyz, front.xyz)), dot(n, right.xyz)); }

            vec3 coatAt(vec3 normal, float radius, bool inside)
            {
                vec3 n = own(uToScene * normal);
                float ring = length(n.xz);
                float around = atan(n.x, inside ? -n.z : n.z) / (2.0 * Pi), down = atan(ring, n.y) / Pi;
                float dense = front.w * float(textureSize(uTexture, 0).x) / (2.0 * Pi * radius * max(0.3, abs(normal.z)) * max(0.2, ring));
                vec3 c = textureAt(vec2(around * front.w + 0.5, down), dense);
                return right.w > 0.5 ? mix(c, color.rgb, 0.35) : c;
            }

            float cover(float line, float gap)
            {
                float covered = uHalf + 0.5 - abs(line - round(line)) * gap;
                return covered <= 0.0 ? 0.0 : min(1.0, covered) * clamp((gap / uHalf - 4.0) / 8.0, 0.0, 1.0);
            }

            float gridAt(vec3 normal, float radius)
            {
                const float Step = Pi / 12.0;
                vec3 n = own(uToScene * normal);
                float ring = length(n.xz), gap = Step * radius;
                float longitude = ring < 1e-6 ? 0.0 : atan(n.z, n.x) / Step;
                return max(cover(atan(n.y, ring) / Step, gap), cover(longitude, gap * ring));
            }

            vec3 pointAt(float z) { return vec3((gl_FragCoord.x - uView.x) / uView.z, (uView.y - gl_FragCoord.y) / uView.z, z); }
            """;

        private const string OpaqueOutput = """

            layout(location = 0) out vec4 outColor;
            layout(location = 1) out int outShape;
            void write(vec3 c, float z, int shape)
            {
                outColor = vec4(sqrt(clamp(c, 0.0, 1.0)), 1.0);
                outShape = shape;
                gl_FragDepth = depthOf(z);
            }
            """;

        private const string SolidPixel = Surface + OpaqueOutput + """

            void main()
            {
                float z = hit(gl_FragCoord.xy);
                vec3 point = pointAt(z), normal, surface = color.rgb;
                if (color.w > 1.5)
                {
                    vec2 place;
                    vec4 change;
                    triangleAt(gl_FragCoord.xy, place, change, normal);
                    if (flags.x > 0.5)
                    {
                        vec2 size = vec2(textureSize(uTexture, 0));
                        float dense = max(length(change.xy * size), length(change.zw * size)) / uView.z;
                        // En halv pixel in från kanten, så att bilden inte blandas med sin motsatta kant.
                        float level = dense > 1.0 ? exp2(floor(log2(dense) + 0.5)) : 1.0;
                        vec2 edge = min(vec2(0.5), 0.5 * level / size);
                        surface = textureAt(clamp(place, edge, 1.0 - edge), dense);
                        if (right.w > 0.5) surface = mix(surface, color.rgb, 0.35);
                    }
                }
                else if (color.w < 0.5)
                {
                    normal = (point - A.xyz) / A.w;
                    if (flags.x > 0.5) surface = coatAt(normal, A.w * uView.z, false);
                }
                else
                {
                    vec3 axis = B.xyz - A.xyz, from = point - A.xyz;
                    float len = length(axis);
                    vec3 u = axis / len;
                    float along = dot(from, u);
                    normal = normalize(from - u * along) - u * ((B.w - A.w) / len);
                    if (flags.x > 0.5)
                    {
                        float around = atan(dot(normal, right.xyz), dot(normal, front.xyz)) / (2.0 * Pi) + 0.5;
                        float radius = A.w + (B.w - A.w) * along / len;
                        float dense = float(textureSize(uTexture, 0).x) / (2.0 * Pi * radius * uView.z * max(0.3, normal.z));
                        surface = textureAt(vec2(around, along / len * front.w), dense);
                        if (right.w > 0.5) surface = mix(surface, color.rgb, 0.35);
                    }
                }
                normal = normalize(normal);
                if (flags.y > 0.5) surface = mix(surface, uGridColor, gridAt(normal, A.w * uView.z));
                float facing = dot(normal, uLight);
                float light = facing > 0.0 ? facing * lightAt(point, normal) : 0.0;
                float ambient = 0.2 + 0.12 * dot(normal, uUp) + 0.13 * max(0.0, normal.z);
                float shine = pow(max(0.0, dot(normal, normalize(uLight + vec3(0.0, 0.0, 1.0)))), 32.0);
                write(surface * (ambient + 0.85 * light) + 0.35 * shine * min(1.0, light * 2.0), z, int(flags.w));
            }
            """;

        private const string BowlPixel = Surface + OpaqueOutput + """

            // Hur mycket av pixeln som täcks av en linje i rutnätet. change är hur linjens läge ändras mellan två pixlar.
            float lineAt(float at, vec2 change, float across)
            {
                float off = abs(at);
                off -= floor(off);
                if (off > 0.5) off = 1.0 - off;
                float slope = length(change);
                if (slope < 1e-9) return 0.0;
                float room = (across / slope / uHalf - 4.0) * 0.125;
                return room <= 0.0 ? 0.0 : clamp(uHalf + 0.5 - off * across / slope, 0.0, 1.0) * min(1.0, room);
            }
            void main()
            {
                vec2 d = vec2(gl_FragCoord.x - (uView.x + A.x * uView.z), gl_FragCoord.y - (uView.y - A.y * uView.z));
                float radius = A.w * uView.z, inside = radius * radius - dot(d, d);
                if (inside <= 0.0) discard;
                float z = A.z - sqrt(inside) / uView.z;
                vec3 point = pointAt(z), normal = (A.xyz - point) / A.w, c;
                float light = max(0.0, dot(normal, uLight));
                if (light > 0.0) light *= lightAt(point, normal);
                float shade = 0.38 + 0.12 * normal.z + 0.6 * light;
                if (flags.x > 0.5) c = coatAt(-normal, radius, true) * shade;
                else
                {
                    float cell = 1.0 / B.x, across = uView.z / cell * normal.z;
                    vec3 scene = (own(uToScene * (point - A.xyz)) + uToScene * A.xyz) * cell; // vridet runt skålens mitt
                    vec3 ex = own(uToScene[0]), ey = own(uToScene[1]), ez = own(uToScene[2]); // skålens axlar ur skärmens
                    float line = max(lineAt(scene.x, vec2(ex.x * normal.z - ez.x * normal.x, ey.x * normal.z - ez.x * normal.y), across),
                                     lineAt(scene.z, vec2(ex.z * normal.z - ez.z * normal.x, ey.z * normal.z - ez.z * normal.y), across));
                    c = color.rgb * shade * (1.0 - 0.55 * line); // Scene3DShapes.GridDarkness
                }
                if (flags.y > 0.5) c = mix(clamp(c, 0.0, 1.0), uGridColor, 0.8 * gridAt(-normal, radius));
                write(c, z, int(flags.w));
            }
            """;

        /// <summary>Tunt glas. Det som är bakom multipliceras med outColor.a, och det andra läggs till.</summary>
        private const string GlassPixel = Surface + """

            uniform sampler2D uDepthMap;
            out vec4 outColor;
            void main()
            {
                float r = A.w * uView.z;
                vec2 at = vec2(gl_FragCoord.x - (uView.x + A.x * uView.z), (uView.y - A.y * uView.z) - gl_FragCoord.y) / r;
                float inside = 1.0 - dot(at, at);
                if (inside <= 0.0) discard;
                vec3 n = vec3(at, sqrt(inside)), add = vec3(0.0);
                float through = 1.0, d = texelFetch(uDepthMap, ivec2(gl_FragCoord.xy), 0).r;
                float behind = d >= 1.0 ? -1e30 : uDepth.x - d * uDepth.y; // djupet till det som redan är ritat
                if (flags.y > 0.5 && A.z - n.z * A.w > behind)
                {
                    float line = 0.3 * gridAt(vec3(n.xy, -n.z), r);
                    add = uGridColor * line;
                    through = 1.0 - line;
                }
                if (A.z + n.z * A.w >= behind)
                {
                    float rim = (1.0 - n.z) * (1.0 - n.z);
                    float shine = pow(max(0.0, dot(n, normalize(uLight + vec3(0.0, 0.0, 1.0)))), 90.0) * 0.2;
                    float alpha = (right.w > 0.5 ? 0.18 : 0.05) + 0.5 * rim * rim;
                    vec3 glass = color.rgb;
                    if (flags.x > 0.5)
                    {
                        alpha = max(alpha, 0.35);
                        glass = coatAt(n, r, false);
                    }
                    add = add * (1.0 - alpha) + glass * alpha + shine;
                    through *= 1.0 - alpha;
                    if (flags.y > 0.5)
                    {
                        float line = 0.8 * gridAt(n, r);
                        add = mix(add, uGridColor, line);
                        through *= 1.0 - line;
                    }
                }
                outColor = vec4(add, through);
            }
            """;

        /// <summary>En triangel som täcker hela bilden.</summary>
        private const string FullVertex = """
            #version 330
            void main() { gl_Position = vec4(gl_VertexID == 1 ? 3.0 : -1.0, gl_VertexID == 2 ? 3.0 : -1.0, 0.0, 1.0); }
            """;

        /// <summary>En svag toning, ljusare uppåt, som en himmel.</summary>
        private const string BackgroundPixel = """
            #version 330
            uniform vec3 uColor;
            uniform vec2 uSize;
            layout(location = 0) out vec4 outColor;
            layout(location = 1) out int outShape;
            void main()
            {
                outColor = vec4(sqrt(clamp(uColor * (1.25 - 0.5 * floor(gl_FragCoord.y) / uSize.y), 0.0, 1.0)), 1.0);
                outShape = 0;
            }
            """;

        /// <summary>Jämnar ut kanterna: en pixel som gränsar till en annan form blandas med sina fyra grannar.</summary>
        private const string SmoothPixel = """
            #version 330
            uniform sampler2D uImage;
            uniform isampler2D uShapes;
            uniform vec2 uSize;
            out vec4 outColor;
            void main()
            {
                ivec2 p = ivec2(gl_FragCoord.xy), size = ivec2(uSize);
                vec3 c = texelFetch(uImage, p, 0).rgb;
                if (p.x > 0 && p.y > 0 && p.x < size.x - 1 && p.y < size.y - 1)
                {
                    const ivec2 X = ivec2(1, 0), Y = ivec2(0, 1);
                    int s = texelFetch(uShapes, p, 0).r;
                    if (s != texelFetch(uShapes, p - X, 0).r || s != texelFetch(uShapes, p + X, 0).r || s != texelFetch(uShapes, p - Y, 0).r || s != texelFetch(uShapes, p + Y, 0).r)
                        c = (4.0 * c + texelFetch(uImage, p - X, 0).rgb + texelFetch(uImage, p + X, 0).rgb + texelFetch(uImage, p - Y, 0).rgb + texelFetch(uImage, p + Y, 0).rgb) / 8.0;
                }
                outColor = vec4(c * c, 1.0);
            }
            """;

        /// <summary>Den färdiga bilden, i skärmens färger och med den översta raden överst.</summary>
        private const string ShowPixel = """
            #version 330
            uniform sampler2D uImage;
            uniform vec2 uSize;
            out vec4 outColor;
            void main()
            {
                ivec2 p = ivec2(gl_FragCoord.xy);
                outColor = vec4(sqrt(clamp(texelFetch(uImage, ivec2(p.x, int(uSize.y) - 1 - p.y), 0).rgb, 0.0, 1.0)), 1.0);
            }
            """;

        /// <summary>En fylld cirkel, en ring, ett streck med runda ändar eller en fylld triangel, i pixlar i vyn, se FlatShape.</summary>
        private const string FlatVertex = """
            #version 330
            layout(location = 0) in vec4 iEnds;  // från och till; en cirkel har sin mitt i båda
            layout(location = 1) in vec4 iColor; // färgen, och sorten: 0 cirkel, 1 ring, 2 streck, 3 triangel
            layout(location = 2) in vec4 iSize;  // radien, och halva linjens bredd; för en triangel hur tät färgen är, 0, och det tredje hörnet
            uniform vec2 uSize;
            flat out vec4 ends, color, size;
            out vec2 at;
            void main()
            {
                ends = iEnds; color = iColor; size = iSize;
                float reach = iSize.x + iSize.y + 1.0;
                vec2 lowest = min(iEnds.xy, iEnds.zw), highest = max(iEnds.xy, iEnds.zw);
                if (iColor.w > 2.5) { lowest = min(lowest, iSize.zw); highest = max(highest, iSize.zw); }
                vec2 low = clamp(lowest - reach, vec2(-1.0), uSize + 1.0), high = clamp(highest + reach, vec2(-1.0), uSize + 1.0);
                at = mix(low, high, vec2(gl_VertexID & 1, gl_VertexID >> 1));
                gl_Position = vec4(at.x / uSize.x * 2.0 - 1.0, 1.0 - at.y / uSize.y * 2.0, 0.0, 1.0);
            }
            """;

        private const string FlatPixel = """
            #version 330
            flat in vec4 ends, color, size;
            in vec2 at;
            uniform int uSoft; // 1 med mjuk kant; annars får varje pixel en av de rena färgerna, som i editorns 2D-vy
            uniform vec2 uSize;
            uniform int uBackdrop; // 1 för streck på bakgrunden, som får samma toning som den
            out vec4 outColor;

            // Hur långt pixeln är från linjen genom a och b, på den sida som turned pekar mot.
            float beyond(vec2 a, vec2 b, float turned)
            {
                vec2 e = b - a, d = at - a;
                return turned * (e.x * d.y - e.y * d.x) / max(length(e), 1e-6);
            }

            void main()
            {
                float outside, dense = 1.0; // hur långt utanför formen pixeln är, och hur tät färgen är
                if (color.w > 2.5)
                {
                    vec2 a = ends.xy, b = ends.zw, c = size.zw;
                    float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x), turned = area > 0.0 ? -1.0 : 1.0;
                    if (area == 0.0) discard; // sedd rakt från kanten
                    outside = max(beyond(a, b, turned), max(beyond(b, c, turned), beyond(c, a, turned))) + 0.5;
                    dense = size.x;
                }
                else if (color.w > 1.5)
                {
                    vec2 along = ends.zw - ends.xy, from = at - ends.xy;
                    outside = length(from - along * clamp(dot(from, along) / max(dot(along, along), 1e-6), 0.0, 1.0)) - size.y;
                }
                else
                {
                    outside = length(at - ends.xy) - size.x;
                    if (color.w > 0.5) outside = abs(outside) - size.y;
                }
                float covered = clamp(0.5 - outside, 0.0, 1.0);
                if (uSoft == 0) covered = step(0.5, covered);
                if (covered <= 0.0) discard;
                outColor = uBackdrop == 1 ? vec4(color.rgb * sqrt(1.25 - 0.5 * floor(gl_FragCoord.y) / uSize.y), 1.0) : vec4(color.rgb, covered * dense);
            }
            """;
    }
}

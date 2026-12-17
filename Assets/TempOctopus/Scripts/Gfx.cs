using System.Collections.Generic;
using UnityEngine;

namespace TempOctopus
{
    /// <summary>
    /// Petits outils graphiques : textures générées en code (bulles, anneaux, rectangles arrondis,
    /// halos, nuage d'encre), quads texturés et textes. Échelle : 1 unité monde = 100 px
    /// (caméra orthographique de taille 5.4 sur un écran 1920x1080).
    /// </summary>
    public static class Gfx
    {
        static Shader shader;
        static Shader Shader
        {
            get
            {
                if (shader != null) return shader;
                shader = Shader.Find("TempOctopus/Unlit Tint");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                return shader;
            }
        }

        public static Material Mat(Texture tex, Color tint)
        {
            var m = new Material(Shader);
            if (tex != null) m.mainTexture = tex;
            m.color = tint;
            return m;
        }

        static readonly Dictionary<Texture, Material> shared = new();

        /// <summary>Matériau partagé par tous les quads d'une même texture (bulles : évite d'en créer des centaines).</summary>
        public static Material SharedMat(Texture tex)
        {
            if (shared.TryGetValue(tex, out var m) && m != null) return m;
            m = Mat(tex, Color.white);
            shared[tex] = m;
            return m;
        }

        /// <summary>Quad texturé (face caméra), avec un ordre d'affichage explicite. Matériau propre au quad.</summary>
        public static MeshRenderer Quad(string name, Transform parent, Texture tex, Vector2 size, int order, Color? tint = null) =>
            Quad(name, parent, Mat(tex, tint ?? Color.white), size, order);

        public static MeshRenderer Quad(string name, Transform parent, Material mat, Vector2 size, int order)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingOrder = order;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        public static void SetTint(Renderer r, Color c)
        {
            if (r != null) r.material.color = c;
        }

        /// <summary>Texte (TextMesh) dont la hauteur de ligne vaut à peu près <paramref name="height"/> unités.</summary>
        public static TextMesh Label(string name, Transform parent, Vector3 localPos, Font font, float height,
                                     Color col, int order, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 96;
            tm.characterSize = height / 9.6f;
            tm.anchor = anchor;
            tm.alignment = anchor switch
            {
                TextAnchor.MiddleLeft or TextAnchor.UpperLeft or TextAnchor.LowerLeft => TextAlignment.Left,
                TextAnchor.MiddleRight or TextAnchor.UpperRight or TextAnchor.LowerRight => TextAlignment.Right,
                _ => TextAlignment.Center
            };
            tm.color = col;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingOrder = order;
            return tm;
        }

        // ------------------------------------------------------------------ textures générées

        static readonly Dictionary<string, Texture2D> cache = new();

        static Texture2D Make(string key, int w, int h, System.Func<float, float, Color> pixel)
        {
            if (cache.TryGetValue(key, out var t) && t != null) return t;
            t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = key };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = pixel(x + 0.5f, y + 0.5f);
            t.SetPixels(px);
            t.Apply(true);
            cache[key] = t;
            return t;
        }

        /// <summary>Superpose b par-dessus a (alpha « over »).</summary>
        static Color Over(Color a, Color b)
        {
            float oa = b.a + a.a * (1f - b.a);
            if (oa <= 0.0001f) return new Color(0, 0, 0, 0);
            Color c = (b * b.a + a * a.a * (1f - b.a)) / oa;
            c.a = oa;
            return c;
        }

        static float Cover(float signedDist) => Mathf.Clamp01(0.5f - signedDist); // anticrénelage ~1 px

        /// <summary>Bulle de la maquette Figma : contour coloré, intérieur translucide, reflet blanc.</summary>
        public static Texture2D Bubble(Color stroke, Color fill, bool glint, int px = 128, float strokePx = 7f)
        {
            string key = $"bubble{ColorUtility.ToHtmlStringRGBA(stroke)}{ColorUtility.ToHtmlStringRGBA(fill)}{glint}{px}{strokePx}";
            float r = px * 0.5f - 1.5f, c = px * 0.5f;
            return Make(key, px, px, (x, y) =>
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                var col = new Color(0, 0, 0, 0);
                float inside = Cover(d - (r - strokePx * 0.5f));
                col = Over(col, Theme.WithAlpha(fill, fill.a * inside));
                float ring = Cover(Mathf.Abs(d - (r - strokePx * 0.5f)) - strokePx * 0.5f);
                col = Over(col, Theme.WithAlpha(stroke, stroke.a * ring));
                if (glint)
                {
                    float gx = c - r * 0.38f, gy = c + r * 0.38f, gr = r * 0.17f;
                    float gd = Mathf.Sqrt((x - gx) * (x - gx) + (y - gy) * (y - gy));
                    col = Over(col, new Color(1, 1, 1, 0.95f * Cover(gd - gr)));
                }
                return col;
            });
        }

        /// <summary>
        /// Note (bulle) façon maquette : contour fin coloré, intérieur à peine teinté,
        /// petit point coloré au centre et petit reflet blanc.
        /// </summary>
        public static Texture2D Note(Color c, int px = 128)
        {
            string key = $"note{ColorUtility.ToHtmlStringRGBA(c)}{px}";
            float m = px * 0.5f, r = m - 2f, stroke = px * 0.045f;
            return Make(key, px, px, (x, y) =>
            {
                float d = Mathf.Sqrt((x - m) * (x - m) + (y - m) * (y - m));
                var col = Theme.WithAlpha(c, 0.14f * Cover(d - r));
                col = Over(col, Theme.WithAlpha(c, Cover(Mathf.Abs(d - (r - stroke * 0.5f)) - stroke * 0.5f)));
                col = Over(col, Theme.WithAlpha(c, Cover(d - r * 0.16f)));                        // point central
                float gx = m - r * 0.42f, gy = m + r * 0.42f;
                float gd = Mathf.Sqrt((x - gx) * (x - gx) + (y - gy) * (y - gy));
                col = Over(col, new Color(1f, 1f, 1f, 0.95f * Cover(gd - r * 0.13f)));             // reflet
                return col;
            });
        }

        /// <summary>Anneau seul (cibles, cercle autour de la pieuvre) : contour coloré, intérieur presque transparent.</summary>
        public static Texture2D Ring(Color c, float strokePx, float fillAlpha = 0.05f, int px = 128)
        {
            string key = $"ring{ColorUtility.ToHtmlStringRGBA(c)}{strokePx}{fillAlpha}{px}";
            float m = px * 0.5f, r = m - 2f;
            return Make(key, px, px, (x, y) =>
            {
                float d = Mathf.Sqrt((x - m) * (x - m) + (y - m) * (y - m));
                var col = Theme.WithAlpha(c, fillAlpha * Cover(d - r));
                return Over(col, Theme.WithAlpha(c, c.a * Cover(Mathf.Abs(d - (r - strokePx * 0.5f)) - strokePx * 0.5f)));
            });
        }

        /// <summary>
        /// Ligne verticale blanche aux bords doux, qui s'estompe aux deux bouts (lignes des notes).
        /// Le dégradé en largeur évite qu'une ligne très fine disparaisse entre deux rangées de pixels.
        /// </summary>
        public static Texture2D FadeLine(int h = 256)
        {
            const int w = 16;
            return Make($"fadeline{h}", w, h, (x, y) =>
            {
                float t = y / h;
                float along = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.18f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - t) / 0.12f));
                float across = 1f - Mathf.Abs(x - w * 0.5f) / (w * 0.5f);
                return new Color(1f, 1f, 1f, along * across * across);
            });
        }

        /// <summary>Disque plein (points de départ des lignes).</summary>
        public static Texture2D Disc(Color c, int px = 64)
        {
            float r = px * 0.5f - 1.5f, m = px * 0.5f;
            return Make($"disc{ColorUtility.ToHtmlStringRGBA(c)}{px}", px, px, (x, y) =>
            {
                float d = Mathf.Sqrt((x - m) * (x - m) + (y - m) * (y - m));
                return Theme.WithAlpha(c, c.a * Cover(d - r));
            });
        }

        /// <summary>Cœur plein (vies du niveau 2), courbe (x² + y² - 1)³ - x²y³ ≤ 0, bords lissés par sur-échantillonnage.</summary>
        public static Texture2D Heart(Color c, int px = 64)
        {
            return Make($"heart{ColorUtility.ToHtmlStringRGBA(c)}{px}", px, px, (x, y) =>
            {
                int inside = 0;
                for (int sy = 0; sy < 3; sy++)
                    for (int sx = 0; sx < 3; sx++)
                    {
                        float u = ((x - 0.5f + (sx + 0.5f) / 3f) / px - 0.5f) * 2.6f;
                        float v = ((y - 0.5f + (sy + 0.5f) / 3f) / px - 0.5f) * 2.6f + 0.12f;
                        float a = u * u + v * v - 1f;
                        if (a * a * a - u * u * v * v * v <= 0f) inside++;
                    }
                return Theme.WithAlpha(c, c.a * inside / 9f);
            });
        }

        /// <summary>Halo doux (allumage des cibles, lueur derrière la pieuvre). Blanc : se teinte avec le matériau.</summary>
        public static Texture2D Glow(int px = 128)
        {
            float m = px * 0.5f;
            return Make($"glow{px}", px, px, (x, y) =>
            {
                float d = Mathf.Sqrt((x - m) * (x - m) + (y - m) * (y - m)) / m;
                float a = Mathf.Clamp01(1f - d);
                return new Color(1, 1, 1, a * a);
            });
        }

        /// <summary>Rectangle arrondi avec bordure (panneaux de score, tuiles).</summary>
        public static Texture2D RoundedRect(int w, int h, float radius, Color fill, Color border, float borderPx)
        {
            string key = $"rr{w}x{h}r{radius}{ColorUtility.ToHtmlStringRGBA(fill)}{ColorUtility.ToHtmlStringRGBA(border)}{borderPx}";
            float hw = w * 0.5f, hh = h * 0.5f;
            return Make(key, w, h, (x, y) =>
            {
                float qx = Mathf.Abs(x - hw) - (hw - radius - 1f);
                float qy = Mathf.Abs(y - hh) - (hh - radius - 1f);
                float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                var col = Theme.WithAlpha(fill, fill.a * Cover(outside));
                if (borderPx > 0f)
                    col = Over(col, Theme.WithAlpha(border, border.a * Cover(Mathf.Abs(outside + borderPx * 0.5f) - borderPx * 0.5f)));
                return col;
            });
        }

        /// <summary>Nuage d'encre noire (carte « Encre noire ») : taches sombres aux bords doux.</summary>
        public static Texture2D InkCloud(int w = 256, int h = 256)
        {
            var rng = new System.Random(7);
            var blobs = new List<Vector3>();
            for (int i = 0; i < 16; i++)
                blobs.Add(new Vector3((float)(0.15 + rng.NextDouble() * 0.7) * w, (float)(0.15 + rng.NextDouble() * 0.7) * h,
                                      (float)(0.16 + rng.NextDouble() * 0.2) * Mathf.Min(w, h)));
            var ink = Theme.Hex("#120e24");
            return Make($"ink{w}x{h}", w, h, (x, y) =>
            {
                float keep = 1f;
                foreach (var b in blobs)
                {
                    float d = Mathf.Sqrt((x - b.x) * (x - b.x) + (y - b.y) * (y - b.y)) / b.z;
                    float a = Mathf.Clamp01(1.25f - d);
                    keep *= 1f - Mathf.Clamp01(a * 1.4f);
                }
                return Theme.WithAlpha(ink, Mathf.Clamp01(1f - keep) * 0.96f);
            });
        }

        /// <summary>Flèche pleine qui pointe vers +x (la table tourne).</summary>
        public static Texture2D Arrow(Color c, int w = 256, int h = 100)
        {
            return Make($"arrow{ColorUtility.ToHtmlStringRGBA(c)}{w}x{h}", w, h, (x, y) =>
            {
                float head = w * 0.62f, mid = h * 0.5f;
                float shaft = x < head && Mathf.Abs(y - mid) < h * 0.17f && x > 4f ? 1f : 0f;
                float hx = (x - head) / (w - 4f - head);
                float tri = x >= head && hx <= 1f && Mathf.Abs(y - mid) < (h * 0.48f) * (1f - hx) ? 1f : 0f;
                return Theme.WithAlpha(c, c.a * Mathf.Max(shaft, tri));
            });
        }

        /// <summary>Texture chargée depuis Resources (bords « clamp » pour éviter les liserés).</summary>
        public static Texture2D Load(string path)
        {
            var t = Resources.Load<Texture2D>(path);
            if (t == null) { Debug.LogWarning($"[TempOctopus] Image '{path}' introuvable dans Resources."); return null; }
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }
    }
}

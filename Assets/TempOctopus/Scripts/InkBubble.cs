using UnityEngine;

namespace TempOctopus
{
    /// <summary>
    /// Une bulle d'encre : sort de la pieuvre (centre) et file en ligne droite
    /// vers le joueur en passant par sa ligne de frappe (hitPos) au temps hitTime.
    /// Bulle longue (length > 0) : une traînée suit la bulle ; il faut maintenir le bouton
    /// jusqu'à ce que la fin de la traînée arrive sur la boule (hitTime + length).
    /// </summary>
    public class InkBubble : MonoBehaviour
    {
        public int player;
        public int lane;
        public float spawnTime;
        public float hitTime;
        public bool resolved;
        /// <summary>Fausse bulle (carte « Banc de sardines ») : la toucher fait perdre des points.</summary>
        public bool fake;

        /// <summary>Durée de maintien (s) ; 0 = bulle normale.</summary>
        public float length;
        /// <summary>Bulle longue en cours de maintien (bouton appuyé à temps, pas encore relâché).</summary>
        public bool holding;
        /// <summary>Bouton physique utilisé pour la bulle longue (la méduse électrique peut échanger les lignes).</summary>
        public int holdButton;
        /// <summary>Niveau 1 : 1er appui fait, la bulle reste posée sur la boule en attendant le 2e appui.</summary>
        public bool pinned;
        /// <summary>Niveau 4 : bulle invisible du motif à rejouer de mémoire (seul son éclatement se voit).</summary>
        public bool hidden;
        /// <summary>Niveau 4 : bulle fantôme, invisible au milieu de la ligne, elle réapparaît avant la cible.</summary>
        public bool ghost;
        /// <summary>Défi de la pieuvre (niveau 3) : bulle dorée à attraper.</summary>
        public bool golden;
        /// <summary>Niveau 2 : bulle à anneau ×2, à frapper 2 fois (l'anneau se brise au 1er appui).</summary>
        public bool doubleTap;
        public GameObject doubleTapFx;
        /// <summary>Niveau 5 : décalage latéral au départ (la bulle change de ligne en route), en unités monde.</summary>
        public Vector3 laneShift;
        /// <summary>Sardine : zigzag latéral (amplitude, en unités monde).</summary>
        public Vector3 wobble;
        float wobblePhase;

        public bool IsHold => length > 0f;
        /// <summary>Déjà sortie de la pieuvre (visible sur la ligne).</summary>
        public bool Launched => director != null && T(director.SongTime) >= 0f;
        public float EndTime => hitTime + length;

        /// <summary>Couleur des gouttelettes quand la bulle éclate (couleur du joueur).</summary>
        public Color burstColor = Color.white;
        /// <summary>En train d'éclater : déjà retirée du jeu, seule l'animation continue.</summary>
        public bool Bursting => bursting;

        const float BurstDuration = 0.22f;
        const int DropCount = 6;
        bool bursting;
        float burstAt;
        float burstT;          // t auquel la bulle a entièrement dépassé la boule -> elle éclate
        Vector3 baseScale;
        Color baseColor;
        Transform[] drops;
        Renderer[] dropRends;
        Vector3[] dropDirs;

        GameDirector director;
        Renderer rend;
        Transform trail;
        Vector3 spawnPos;
        Vector3 hitPos;        // position de la boule fixe : atteinte EXACTEMENT à hitTime (t = 1)
        Vector3 endPos;        // bout de la ligne-guide (bord du carré) : fin de course, vers le joueur
        float endT;            // valeur de t à laquelle la bulle atteint endPos (> 1)
        float trailWidth;

        public void Init(GameDirector director, int player, int lane,
                         float spawnTime, float hitTime, Vector3 spawnPos, Vector3 hitPos, Vector3 endPos,
                         float length = 0f, Texture trailTex = null, float trailWidth = 0.4f)
        {
            this.director = director;
            this.player = player;
            this.lane = lane;
            this.spawnTime = spawnTime;
            this.hitTime = hitTime;
            this.spawnPos = spawnPos;
            this.hitPos = hitPos;
            this.endPos = endPos;
            this.length = Mathf.Max(0f, length);
            this.trailWidth = trailWidth;
            // Vitesse constante calée sur le trajet spawn -> boule en (hitTime - spawnTime).
            // La bulle continue ensuite au-delà de la boule à la même vitesse jusqu'au bord du carré.
            float segHit = (hitPos - spawnPos).magnitude;
            endT = segHit > 0.0001f ? (endPos - spawnPos).magnitude / segHit : 1f;
            // Éclate une fois la boule dépassée d'un diamètre de bulle (elle ne la recouvre plus).
            burstT = segHit > 0.0001f ? 1f + director.bubbleSize / segHit : 1f;
            transform.position = spawnPos;
            rend = GetComponent<Renderer>();
            wobblePhase = Random.Range(0f, 6.28f);

            if (IsHold && trailTex != null)
            {
                var q = Gfx.Quad("HoldTrail", director.transform, trailTex, Vector2.one, rend.sortingOrder);
                q.transform.rotation = transform.rotation;
                trail = q.transform;
                trail.gameObject.SetActive(false);
            }
        }

        float T(float time) => (time - spawnTime) / Mathf.Max(0.0001f, hitTime - spawnTime);

        void Update()
        {
            if (bursting) { AnimateBurst(); return; }
            float now = director.SongTime;
            // t = 0 au spawn (centre), 1 pile sur la boule (hitTime), > 1 au-delà (vers le joueur).
            float t = T(now);
            // Bulle longue maintenue (ou en attente du 2e appui) : la tête reste sur la boule, la traînée s'y vide.
            bool stay = holding || pinned;
            float headT = stay ? Mathf.Min(t, 1f) : t;
            // Cachée tant qu'elle n'est pas encore partie (carte « Courant marin » : départ retardé, trajet plus rapide),
            // et toujours pour une bulle du motif à rejouer de mémoire.
            bool visible = t >= 0f && !hidden;
            if (rend != null && rend.enabled != visible) rend.enabled = visible;
            var pos = Vector3.LerpUnclamped(spawnPos, hitPos, Mathf.Max(0f, headT));
            // niveau 5 : part d'une autre ligne et glisse vers la bonne entre 35 % et 65 % du trajet
            if (laneShift != Vector3.zero) pos += laneShift * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.65f, headT)));
            // sardine : nage en zigzag (s'arrête près de la cible pour rester jouable)
            if (wobble != Vector3.zero) pos += wobble * Mathf.Sin(now * 9f + wobblePhase) * Mathf.Clamp01((1f - headT) * 3f);
            transform.position = pos;
            // niveau 4 : bulle fantôme, s'efface au milieu puis revient
            if (ghost && rend != null && visible)
            {
                float g = Mathf.Min(Mathf.InverseLerp(0.3f, 0.42f, headT), 1f - Mathf.InverseLerp(0.66f, 0.8f, headT));
                var c = rend.material.color; c.a = 1f - 0.92f * Mathf.Clamp01(g); rend.material.color = c;
            }

            if (trail != null)
            {
                // la queue part de la pieuvre « length » secondes après la tête
                float tailT = Mathf.Max(0f, T(now - length));
                if (stay) tailT = Mathf.Min(tailT, 1f);
                var head = transform.position;
                var tail = Vector3.LerpUnclamped(spawnPos, hitPos, tailT);
                float len = (head - tail).magnitude;
                bool show = visible && len > 0.01f;
                if (trail.gameObject.activeSelf != show) trail.gameObject.SetActive(show);
                if (show)
                {
                    var mid = (head + tail) * 0.5f;
                    trail.position = new Vector3(mid.x, mid.y, head.z + 0.05f);
                    trail.localScale = new Vector3(trailWidth, len, 1f);
                }
            }

            // Fenêtre de frappe passée sans appui : ratée, elle éclate juste après les boules fixes.
            if (!resolved && now > hitTime + director.HitWindow)
                director.NotifyMissed(this);
            if (bursting) return;

            // Sécurité (normalement la bulle a déjà éclaté au moment où elle a été jugée) :
            // éclate une fois les boules fixes dépassées, et le bord du carré reste une limite.
            float lastT = IsHold ? T(now - length) : t;
            if (stay) return;
            if (resolved && lastT >= burstT) Burst();
            else if (lastT >= endT) Finish();
        }

        /// <summary>Retire la bulle (et sa traînée) sans animation.</summary>
        public void Finish()
        {
            director.Forget(this);
            Destroy(gameObject);
        }

        /// <summary>Coup réussi : la bulle éclate pile sur sa boule fixe (même frappée un peu tôt ou un peu tard).</summary>
        public void BurstOnLine()
        {
            transform.position = hitPos;
            Burst();
        }

        /// <summary>
        /// Fait éclater la bulle là où elle est : elle quitte tout de suite le jeu (plus de coup possible, ne bloque pas
        /// la fin du niveau), gonfle en s'effaçant et projette quelques gouttelettes.
        /// </summary>
        public void Burst()
        {
            if (bursting) return;
            bursting = true;
            holding = false;
            pinned = false;
            resolved = true;
            burstAt = Time.time;
            director.Forget(this);
            if (trail != null) trail.gameObject.SetActive(false);

            baseScale = transform.localScale;
            baseColor = rend != null ? rend.material.color : Color.white;
            int order = rend != null ? rend.sortingOrder : 0;
            var dropTex = Gfx.Disc(Color.white, 32);
            float size = director.bubbleSize * 0.2f;
            float spin = Random.Range(0f, 60f);
            drops = new Transform[DropCount];
            dropRends = new Renderer[DropCount];
            dropDirs = new Vector3[DropCount];
            for (int i = 0; i < DropCount; i++)
            {
                float a = (spin + i * 360f / DropCount) * Mathf.Deg2Rad;
                dropDirs[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var q = Gfx.Quad("BurstDrop", director.transform, dropTex, Vector2.one * size, order, burstColor);
                q.transform.position = transform.position;
                drops[i] = q.transform;
                dropRends[i] = q;
            }
            AnimateBurst();
        }

        void AnimateBurst()
        {
            float k = (Time.time - burstAt) / BurstDuration;
            if (k >= 1f) { Destroy(gameObject); return; }
            float e = 1f - (1f - k) * (1f - k);   // ease-out
            transform.localScale = baseScale * (1f + 0.6f * e);
            if (rend != null) rend.material.color = Theme.WithAlpha(baseColor, baseColor.a * (1f - k));
            float reach = director.bubbleSize * (0.35f + 0.6f * e);
            for (int i = 0; i < drops.Length; i++)
            {
                if (drops[i] == null) continue;
                drops[i].position = transform.position + dropDirs[i] * reach + Vector3.back * 0.01f;
                drops[i].localScale = Vector3.one * director.bubbleSize * 0.2f * (1f - 0.5f * k);
                dropRends[i].material.color = Theme.WithAlpha(burstColor, 1f - k);
            }
        }

        void OnDestroy()
        {
            if (trail != null) Destroy(trail.gameObject);
            if (drops != null)
                foreach (var d in drops) if (d != null) Destroy(d.gameObject);
        }
    }
}

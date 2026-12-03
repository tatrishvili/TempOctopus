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

        public bool IsHold => length > 0f;
        public float EndTime => hitTime + length;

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
            transform.position = spawnPos;
            rend = GetComponent<Renderer>();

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
            float now = director.SongTime;
            // t = 0 au spawn (centre), 1 pile sur la boule (hitTime), > 1 au-delà (vers le joueur).
            float t = T(now);
            // Bulle longue maintenue : la tête reste sur la boule, la traînée s'y vide.
            float headT = holding ? Mathf.Min(t, 1f) : t;
            // Cachée tant qu'elle n'est pas encore partie (carte « Courant marin » : départ retardé, trajet plus rapide).
            if (rend != null && rend.enabled != (t >= 0f)) rend.enabled = t >= 0f;
            transform.position = Vector3.LerpUnclamped(spawnPos, hitPos, Mathf.Max(0f, headT));

            if (trail != null)
            {
                // la queue part de la pieuvre « length » secondes après la tête
                float tailT = Mathf.Max(0f, T(now - length));
                if (holding) tailT = Mathf.Min(tailT, 1f);
                var head = transform.position;
                var tail = Vector3.LerpUnclamped(spawnPos, hitPos, tailT);
                float len = (head - tail).magnitude;
                bool show = t >= 0f && len > 0.01f;
                if (trail.gameObject.activeSelf != show) trail.gameObject.SetActive(show);
                if (show)
                {
                    var mid = (head + tail) * 0.5f;
                    trail.position = new Vector3(mid.x, mid.y, head.z + 0.05f);
                    trail.localScale = new Vector3(trailWidth, len, 1f);
                }
            }

            if (!resolved && now > hitTime + director.HitWindow)
                director.NotifyMissed(this);

            // Disparition une fois le bord du carré atteint (fin de la ligne-guide), coup réussi ou non.
            float lastT = IsHold ? T(now - length) : t;
            if (!holding && lastT >= endT) Finish();
        }

        /// <summary>Retire la bulle (et sa traînée).</summary>
        public void Finish()
        {
            director.Forget(this);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (trail != null) Destroy(trail.gameObject);
        }
    }
}

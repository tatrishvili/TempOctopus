using UnityEngine;

namespace TempOctopus
{
    /// <summary>
    /// Une bulle d'encre : sort de la pieuvre (centre) et file en ligne droite
    /// vers le joueur en passant par sa ligne de frappe (hitPos) au temps hitTime.
    /// </summary>
    public class InkBubble : MonoBehaviour
    {
        public int player;
        public int lane;
        public float spawnTime;
        public float hitTime;
        public bool resolved;

        GameDirector director;
        Vector3 spawnPos;
        Vector3 hitPos;        // position de la boule fixe : atteinte EXACTEMENT à hitTime (t = 1)
        Vector3 endPos;        // bout de la ligne-guide (bord du carré) : fin de course, vers le joueur
        float endT;            // valeur de t à laquelle la bulle atteint endPos (> 1)

        public void Init(GameDirector director, int player, int lane,
                         float spawnTime, float hitTime, Vector3 spawnPos, Vector3 hitPos, Vector3 endPos)
        {
            this.director = director;
            this.player = player;
            this.lane = lane;
            this.spawnTime = spawnTime;
            this.hitTime = hitTime;
            this.spawnPos = spawnPos;
            this.hitPos = hitPos;
            this.endPos = endPos;
            // Vitesse constante calée sur le trajet spawn -> boule en (hitTime - spawnTime).
            // La bulle continue ensuite au-delà de la boule à la même vitesse jusqu'au bord du carré.
            float segHit = (hitPos - spawnPos).magnitude;
            endT = segHit > 0.0001f ? (endPos - spawnPos).magnitude / segHit : 1f;
            transform.position = spawnPos;
        }

        void Update()
        {
            // t = 0 au spawn (centre), 1 pile sur la boule (hitTime), > 1 au-delà (vers le joueur).
            float denom = Mathf.Max(0.0001f, hitTime - spawnTime);
            float t = (director.SongTime - spawnTime) / denom;
            transform.position = Vector3.LerpUnclamped(spawnPos, hitPos, t);

            if (!resolved && director.SongTime > hitTime + director.HitWindow)
                director.NotifyMissed(this);

            // Disparition une fois le bord du carré atteint (fin de la ligne-guide), coup réussi ou non.
            if (t >= endT)
            {
                director.Forget(this);
                Destroy(gameObject);
            }
        }
    }
}

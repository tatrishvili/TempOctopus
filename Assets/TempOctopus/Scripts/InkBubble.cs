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
        Vector3 endPos; // au-delà de la ligne de frappe, pour l'effet "fonce vers le joueur"

        public void Init(GameDirector director, int player, int lane,
                         float spawnTime, float hitTime, Vector3 spawnPos, Vector3 endPos)
        {
            this.director = director;
            this.player = player;
            this.lane = lane;
            this.spawnTime = spawnTime;
            this.hitTime = hitTime;
            this.spawnPos = spawnPos;
            this.endPos = endPos;
            transform.position = spawnPos;
        }

        void Update()
        {
            // t = 0 au spawn (centre), 1 à la ligne de frappe, >1 au-delà (vers le joueur).
            float denom = Mathf.Max(0.0001f, hitTime - spawnTime);
            float t = (director.SongTime - spawnTime) / denom;
            transform.position = Vector3.LerpUnclamped(spawnPos, endPos, t);

            if (!resolved && director.SongTime > hitTime + director.HitWindow)
                director.NotifyMissed(this);

            if (director.SongTime > hitTime + director.DespawnAfter)
            {
                director.Forget(this);
                Destroy(gameObject);
            }
        }
    }
}

using UnityEngine;

namespace CastleOfTheD20.Combat
{
    /// <summary>The orange glow inside a pumpkin an acolyte has lit; it goes out when the pumpkin falls or the fight is retried.</summary>
    public class LitPumpkinGlow : MonoBehaviour
    {
        private EnemyUnit owner;
        private Light glow;

        public static void Attach(EnemyUnit unit)
        {
            if (unit == null || unit.GetComponentInChildren<LitPumpkinGlow>() != null) return;
            var go = new GameObject("Lit_Glow");
            go.layer = 2;
            go.transform.SetParent(unit.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            LitPumpkinGlow lit = go.AddComponent<LitPumpkinGlow>();
            lit.owner = unit;
            lit.glow = go.AddComponent<Light>();
            lit.glow.type = LightType.Point;
            lit.glow.color = new Color(1f, 0.6f, 0.15f);
            lit.glow.range = 4.5f;
            lit.glow.intensity = 3f;
        }

        private void Update()
        {
            if (owner == null || !owner.IsAlive || owner.BonusDamageDieSides <= 0)
            {
                Destroy(gameObject);
                return;
            }
            glow.intensity = 2.6f + Mathf.Sin(Time.time * 9f) * 0.6f;
        }
    }
}

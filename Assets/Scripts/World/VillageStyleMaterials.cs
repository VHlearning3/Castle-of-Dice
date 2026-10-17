using UnityEngine;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Materials for props built in code (signs, pickups, notes), in the look of the LowPolyVillageAll pack:
    /// a copy of a template in Resources/VillageStyle (shader "CastleOfDice/Village Triplanar" with a painted
    /// detail swatch) tinted with the given colour. Returns null when the template is missing, so callers keep
    /// their plain Lit fallback.
    /// </summary>
    public static class VillageStyleMaterials
    {
        public enum Kind { Wood, Iron, Plaster, Brick, Floor }

        private static readonly Material[] templates = new Material[5];
        private static readonly bool[] looked = new bool[5];

        public static Material Make(Kind kind, string name, Color color, float smoothness = -1f)
        {
            int i = (int)kind;
            if (!looked[i])
            {
                looked[i] = true;
                templates[i] = Resources.Load<Material>("VillageStyle/VS_Template_" + kind);
            }
            if (templates[i] == null) return null;
            var m = new Material(templates[i]) { name = name };
            m.SetColor("_BaseColor", color);
            if (smoothness >= 0f) m.SetFloat("_Smoothness", smoothness);
            return m;
        }
    }
}

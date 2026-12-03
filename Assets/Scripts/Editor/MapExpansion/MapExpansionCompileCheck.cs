using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>Batch no-op used to check that the project compiles:
    /// <c>-executeMethod CastleOfTheD20.Editor.MapExpansionCompileCheck.Run</c>.</summary>
    public static class MapExpansionCompileCheck
    {
        public static void Run() => Debug.Log("[MapExpansion] compile check OK");
    }
}

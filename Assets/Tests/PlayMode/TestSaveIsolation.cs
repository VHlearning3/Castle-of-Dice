using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Core;

/// <summary>
/// Keeps test runs out of the player's real save (CastleOfDice_SaveData): for the whole PlayMode assembly every
/// save and load goes to <see cref="Key"/>, which is deleted afterwards, and the dice start from a fixed seed so a
/// run can be repeated (tests that set their own seed keep it). No namespace, so it wraps every test here.
/// </summary>
[SetUpFixture]
public class TestSaveIsolation
{
    /// <summary>PlayerPrefs slot of test runs.</summary>
    public const string Key = "CastleOfDice_SaveData_Test";

    /// <summary>Seed of the dice for the whole run.</summary>
    public const int DiceSeed = 20261129;

    /// <summary>Points saves back at the test slot (after a test that set the override to null or its own key).</summary>
    public static void Restore()
    {
#if UNITY_EDITOR
        SaveSystem.EditorSaveKeyOverride = Key;
        SaveSystem.EditorTestRunSaveKey = Key;
#endif
    }

    [OneTimeSetUp]
    public void UseTestSlot()
    {
        Restore();
        DiceSystem.SetSeed(DiceSeed);
    }

    [OneTimeTearDown]
    public void DropTestSlot()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
#if UNITY_EDITOR
        SaveSystem.EditorSaveKeyOverride = null;
        SaveSystem.EditorTestRunSaveKey = null;
#endif
        DiceSystem.ResetRandom();
    }
}

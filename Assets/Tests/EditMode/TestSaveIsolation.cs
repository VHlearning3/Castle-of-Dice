using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Core;

/// <summary>
/// Keeps test runs out of the player's real save (CastleOfDice_SaveData): for the whole EditMode assembly every
/// save and load goes to <see cref="Key"/>, which is deleted afterwards. No namespace, so it wraps every test here.
/// </summary>
[SetUpFixture]
public class TestSaveIsolation
{
    /// <summary>PlayerPrefs slot of test runs.</summary>
    public const string Key = "CastleOfDice_SaveData_Test";

    /// <summary>Points saves back at the test slot (after a test that set the override to null or its own key).</summary>
    public static void Restore()
    {
        SaveSystem.EditorSaveKeyOverride = Key;
        SaveSystem.EditorTestRunSaveKey = Key;
    }

    [OneTimeSetUp]
    public void UseTestSlot() => Restore();

    [OneTimeTearDown]
    public void DropTestSlot()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
        SaveSystem.EditorSaveKeyOverride = null;
        SaveSystem.EditorTestRunSaveKey = null;
    }
}

namespace RhythmDoctor.Archipelago.Patches.Gameplay;

[HarmonyPatch]
internal static class RhythmDogtorLevelPatch
{
  // FIXME: Minor visual bug, Mr Stevendog doesn't show up properly on the pager.

  [HarmonyPatch(typeof(scnLevelSelect), nameof(scnLevelSelect.LoadLevelData))]
  [HarmonyPostfix]
  private static void AddRhythmDogtorPatch(scnLevelSelect __instance)
  {
    Plugin.Logger.LogDebug("Creating Rhythm Dogtor entity");

    // Visual
    SelectableCharacter character = (SelectableCharacter)__instance.FindSelectableEntity("3-X");
    character.bpmHard = character.bpmNormal;
    character.hardEnabled = true;
    character.charactersHard = [Character.Adog];
    // see GoToRhythmDogtorPatch, setting level to Lesmis causes rank to bug.
    character.levels[Difficulty.Hard] = Bindings.RHYTHM_DOGTOR_LEVEL;
    character.portraitsHard = [Character.MrStevendog, Character.Adog]; // FIXME: broken

    // Heart Monitor
    // Requires entry in GC.levelMetadata otherwise throws KeyNotFoundException
    if (!GC.levelMetadata.ContainsKey(Level.MyLevel))
    {
      Plugin.Logger.LogDebug("Creating Rhythm Dogtor metadata");

      LevelMetadata lesmisMetadata = GC.levelMetadata[Level.Lesmis];
      GuestData guestData1 = new() // Hameer Zawawi
      {
        link = lesmisMetadata.guest1.link,
        linkType = lesmisMetadata.guest1.linkType,
        name = lesmisMetadata.guest1.name,
        type = "Mix", // from Vocals and Mix
      };
      GuestData guestData2 = new() // Morphious86 - this replaces Kaisha who did the vocals for 3-X
      {
        link = "https://x.com/Morphious86",
        linkType = "Twitter",
        name = "Morphious86",
        type = "VocalsAndArt", // I mean... I guess? I think?
      };
      LevelMetadata rhythmDogtorMetadata = new()
      {
        id = "3-DOG",
        type = lesmisMetadata.type,
        portraits = [Character.MrStevendog, Character.Adog], // original: MrStevenson, Paige
        characters = [Character.Adog], // original: Paige
        guest1 = guestData1,
        guest2 = guestData2,
        guest3 = null,
        guest4 = null,
      };

      GC.levelMetadata.Add(Level.MyLevel, rhythmDogtorMetadata);
    }
  }

  [HarmonyPatch(typeof(scnLevelSelect), nameof(scnLevelSelect.GoToLevelSequence))]
  [HarmonyPrefix]
  private static void GoToRhythmDogtorPatch(ref string levelToGo, scnLevelSelect __instance)
  {
    if (__instance.currentDifficulty != Difficulty.Hard)
      return;
    if (RDUtils.ParseEnum<Level>(levelToGo) != Bindings.RHYTHM_DOGTOR_LEVEL)
      return;

    Plugin.Logger.LogInfo("Going to Rhythm Dogtor...");
    // Due to the loadDogMode check, this does not get overwritten to Lesmis.
    Persistence.SetLastPlayedLevel(Bindings.RHYTHM_DOGTOR_LEVEL);
    levelToGo = nameof(Level.Lesmis);
    scnGame.loadDogMode = true;
  }

  [HarmonyPatch(typeof(Rankscreen), nameof(Rankscreen.ShowAndSaveRank))]
  [HarmonyPrefix]
  private static void SaveRhythmDogtorRankPatch(bool bossLevelFailed, Rankscreen __instance)
  {
    if (bossLevelFailed)
      return;
    if (__instance.game.levelIdentifier != nameof(Level.Lesmis))
      return;
    if (!__instance.game.currentLevel.dogMode)
      return;

    Plugin.Logger.LogInfo("Saving Rhythm Dogtor rank...");
    Persistence.SetLevelRank(Bindings.RHYTHM_DOGTOR_LEVEL, __instance.game.currentLevel.GetRankFromMistakes());
  }

  /// <summary>
  /// Show Adog even if One Shift More has been cleared.
  /// </summary>
  [HarmonyPatch(typeof(scnLevelSelect), nameof(scnLevelSelect.SetDifficulty))]
  [HarmonyPrefix]
  private static void ShowAdogPatch(Difficulty newDifficulty, scnLevelSelect __instance)
  {
    void ShowSleepingPaige()
    {
      // On newer versions of RD (at least build 22503918) the Entity's shaderRenderer is
      // not guaranteed to be non-null.
      // Naively setting .visible to false may throw NRE.
      if (__instance.sleepingPaige.shaderRenderer is not null)
      {
        __instance.sleepingPaige.visible = true;
      }
      else
      {
        Plugin.Logger.LogWarning($"[{nameof(RhythmDogtorLevelPatch)}] Sleeping Paige shader renderer is null");
      }
    }
    void HideSleepingPaige()
    {
      // On newer versions of RD (at least build 22503918) the Entity's shaderRenderer is
      // not guaranteed to be non-null.
      // Naively setting .visible to false may throw NRE.
      if (__instance.sleepingPaige.shaderRenderer is not null)
      {
        __instance.sleepingPaige.visible = false;
      }
      else
      {
        Plugin.Logger.LogWarning($"[{nameof(RhythmDogtorLevelPatch)}] Sleeping Paige shader renderer is null");
      }
    }

    // TODO: Art of Adog sleeping on the pet bed, maybe?
    // if (Persistence.GetLevelRank(Level.MyLevel).passed)
    // {
    // }

    // By default the 3-X GameObject is hidden when Lesmis is cleared.
    switch (newDifficulty)
    {
      case Difficulty.Normal:
        if (Persistence.GetLevelRank(Level.Lesmis).passed) // PaigeEnding->paige_stays
        {
          __instance.FindSelectableEntity("3-X").gameObject.SetActive(false);
          if (Persistence.GetPaigeEnding()) // paige_stays
            ShowSleepingPaige();
          else
            HideSleepingPaige();
        }
        else
        {
          // show Paige silhouette
          __instance.FindSelectableEntity("3-X").gameObject.SetActive(true);
          HideSleepingPaige();
        }
        break;
      case Difficulty.Hard:
        // TODO: Edit the DogWard_Right image to include the new ward edits and show it here
        __instance.FindSelectableEntity("3-X").gameObject.SetActive(true);
        HideSleepingPaige();
        break;
    }
  }
}

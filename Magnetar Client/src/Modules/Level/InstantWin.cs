using UnityEngine;
using static Magnetar_Client.GameData;
using static Magnetar_Client.Utils.Magnetar_Logger;

#if MELONLOADER
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

/// <summary>
/// One-shot Level module that immediately triggers victory and summons the level trophy
/// in both standard and Parallel Universe boards.
/// </summary>
public class InstantWin : Module
{
    public override string Name { get; set; } = "Instant Win";
    public override string Description { get; set; } = "Immediately triggers victory and summons the level trophy.";
    public override string SearchHints { get; set; } = "instantwin instawin win trophy award victory finishlevel " +
        "endlevel skiplevel autowin completelevel summontrophy spawntrophy beatlevel";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Level;

    public static InstantWin instance;

    public InstantWin()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
    }

    public override void OnEnable()
    {
        try
        {
            SummonTrophy();
        }
        finally
        {
            Active = false;
        }
    }

    private static void SummonTrophy()
    {
        if (!BoardInstanceIsNull && BoardInstance != null)
        {
            TriggerClassicWin(BoardInstance);
            return;
        }

        if (!PuBoardInstanceIsNull && PuBoardInstance != null)
        {
            TriggerPuWin(PuBoardInstance);
        }
    }

    private static void TriggerClassicWin(Board board)
    {
        if (board.over) return;

        if (board.boardVicotry != null)
        {
            board.boardVicotry.Win();
            return;
        }

        board.over = true;
        if (board.boardStatistics != null)
        {
            board.boardStatistics.GameOver(GameResult.Victory);
        }
        Lawnf.SetAward(board, Vector2.zero, killZombie: false, fake: false);
    }

    private static void TriggerPuWin(PuBoard board)
    {
        if (board.theStatus == PuBoardStatus.Victory) return;

        if (!board.ShowVictoryTrophy())
        {
            DebugLogger.Warning("[InstantWin] Parallel Universe ShowVictoryTrophy returned false (save may have failed).");
        }
    }
}

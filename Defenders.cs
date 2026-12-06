///Defenders.cs

using System.Collections.Generic;
using UnityEngine;
using HeistSim.Core;

/// <summary>
/// PLAYER-EDITABLE SCRIPT: DEFENDERS STRATEGY
/// ------------------------------------------
/// Give ONLY this file to the Defending team.
/// Each of the 5 defenders (IDs 0..4) can define:
///   1) Which of the 2 underground spawn points they start at via GetSpawnPointIndex(id):
///        0 = Island 3 Spawn (D_L17, near rocky yard / hospital)
///        1 = Island 2 Spawn (D_R7, near factory smokestack)
///      You can split the 5 defenders however you want (e.g., 3-2, 2-3, 4-1, etc.).
///   2) A connected underground tunnel path using SetPath(id, "D_R7", "D_R6", ...).
///   3) Up to 5 underground nodes where they drop their 3 single-use freeze traps using SetTrapNodes(id, ...).
/// </summary>
public class Defenders : MonoBehaviour
{
    private readonly Dictionary<int, List<string>> plannedPaths = new Dictionary<int, List<string>>();
    private readonly Dictionary<int, HashSet<string>> trapTargetNodes = new Dictionary<int, HashSet<string>>();
    private readonly Dictionary<int, string> lastNodeByAgent = new Dictionary<int, string>();
    private readonly Dictionary<int, int> pathProgress = new Dictionary<int, int>();

    /// <summary>
    /// Choose which Defender spawn point each of the 5 defenders (IDs 0..4) starts at:
    ///   0 = Island 3 Spawn (D_L17)
    ///   1 = Island 2 Spawn (D_R7)
    /// Default is a 3-2 split (Defenders 0,1,2 on Island 3; Defenders 3,4 on Island 2).
    /// </summary>
    public int GetSpawnPointIndex(int defenderId)
    {
        return defenderId < 3 ? 0 : 1;
    }

    public void OnMatchStart(MatchContext context)
    {
        plannedPaths.Clear();
        trapTargetNodes.Clear();
        lastNodeByAgent.Clear();

        for (int id = 0; id < 5; id++)
        {
            plannedPaths[id] = new List<string>();
            trapTargetNodes[id] = new HashSet<string>();
            pathProgress[id] = 0;
        }

        // --- EXAMPLE STRATEGY (Edit your 5 defenders' tunnel routes & up to 3 trap nodes each) ---
        SetPath(0, "D_L17", "D_L16", "D_L18", "D_L24", "D_L23", "D_L22", "D_L21", "D_L20", "D_L11", "D_L6", "D_L5", "D_L4", "D_L3");
        SetPath(1, "D_L17", "D_L16", "D_L18", "D_L24", "D_L23", "D_L22", "D_L21", "D_L20", "D_L11", "D_L10", "D_L9", "D_L8", "D_L7", "D_L6");
        SetPath(2, "D_L17", "D_L16", "D_L15", "D_L14", "D_L13", "D_L3", "D_L4", "D_L5", "D_L6", "D_L11", "D_L20");
        SetPath(3, "D_R7", "D_R6", "D_R5", "D_R4", "D_R3", "D_R2", "D_R3", "D_R4", "D_R5", "D_R6", "D_R7", "D_R14", "D_R15", "D_R11", "D_R12", "D_R13");
        SetPath(4, "D_R7", "D_R14", "D_R15", "D_R11", "D_R12", "D_R13", "D_R12", "D_R11", "D_R15", "D_R14", "D_R20", "D_R19", "D_R18", "D_R17", "D_R18", "D_R19", "D_R20");

        SetTrapNodes(0, "D_L11", "D_L20", "D_L21", "D_L22", "D_L24");
        SetTrapNodes(1, "D_L7", "D_L8", "D_L9", "D_L10", "D_L11");
        SetTrapNodes(2, "D_L3", "D_L13", "D_L14", "D_L15", "D_L16");
        SetTrapNodes(3, "D_R7", "D_R14");
        SetTrapNodes(4, "D_R14", "D_R20", "D_R19");
    }

    protected void SetPath(int agentId, params string[] nodeIds)
    {
        plannedPaths[agentId] = new List<string>(nodeIds);
    }

    protected void SetTrapNodes(int agentId, params string[] nodeIds)
    {
        trapTargetNodes[agentId] = new HashSet<string>(nodeIds);
    }

    public DefenderAction DecideAction(AgentSnapshot self, MatchContext context)
    {
        bool shouldPlantTrap = false;
        trapTargetNodes.TryGetValue(self.agentId, out HashSet<string> targets);

        // 1. Drop a trap (up to 5 per defender) at planned underground nodes
        if (self.trapsRemaining > 0 && targets != null && targets.Contains(self.currentNodeId))
        {
            shouldPlantTrap = true;
        }

        // 2. Follow explicit path using tracked progression
        MoveDirection chosenDir = MoveDirection.None;

        if (plannedPaths.TryGetValue(self.agentId, out var path) &&
            path.Count > 0 &&
            pathProgress.TryGetValue(self.agentId, out int idx))
        {
            // Advance progress only after actually arriving at the next planned node
            if (idx + 1 < path.Count && self.currentNodeId == path[idx + 1])
            {
                idx++;
                pathProgress[self.agentId] = idx;
            }

            // Move toward the next node in the path
            if (idx + 1 < path.Count)
            {
                chosenDir = self.GetDirectionToNeighbor(path[idx + 1]);
            }
        }

        lastNodeByAgent[self.agentId] = self.currentNodeId;
        return DefenderAction.Move(chosenDir, shouldPlantTrap);
    }

    private MoveDirection ChooseDirectionTowardPoint(AgentSnapshot self, Vector2 targetPos)
    {
        lastNodeByAgent.TryGetValue(self.agentId, out string previousNode);

        Vector2 toTarget = (targetPos - self.position).normalized;
        MoveDirection bestDir = MoveDirection.None;
        float bestScore = float.NegativeInfinity;

        EvaluateCandidate(self.canGoUp, self.upNodeId, MoveDirection.Up, Vector2.up, toTarget, previousNode, ref bestDir, ref bestScore);
        EvaluateCandidate(self.canGoDown, self.downNodeId, MoveDirection.Down, Vector2.down, toTarget, previousNode, ref bestDir, ref bestScore);
        EvaluateCandidate(self.canGoLeft, self.leftNodeId, MoveDirection.Left, Vector2.left, toTarget, previousNode, ref bestDir, ref bestScore);
        EvaluateCandidate(self.canGoRight, self.rightNodeId, MoveDirection.Right, Vector2.right, toTarget, previousNode, ref bestDir, ref bestScore);

        return bestDir;
    }

    private void EvaluateCandidate(
        bool canGo,
        string neighborId,
        MoveDirection dir,
        Vector2 dirVector,
        Vector2 toTarget,
        string previousNode,
        ref MoveDirection bestDir,
        ref float bestScore)
    {
        if (!canGo) return;

        float score = Vector2.Dot(dirVector, toTarget);
        if (!string.IsNullOrEmpty(previousNode) && neighborId == previousNode)
            score -= 2.5f;

        if (score > bestScore)
        {
            bestScore = score;
            bestDir = dir;
        }
    }
}

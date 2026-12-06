using System.Collections.Generic;
using UnityEngine;
using HeistSim.Core;

/// <summary>
/// AUTONOMOUS ATTACKERS STRATEGY SUITE (parth_atackers.cs)
/// -------------------------------------------------------
/// - `AutoProbeAndCounter` (default): Launches 2 fast probes (East + West), holds
///   Agents 2..4 safely at Node "1", detects where the opponent's traps froze the
///   probes, and automatically deploys the best counter-strategy for Agents 2..4.
/// - Or set `ActiveStrategy` to any of the 5 specific strategies directly once you
///   inspect the opponent's Defenders.cs.
/// </summary>
public class Attackers : MonoBehaviour
{
    public enum StrategyMode
    {
        AutoProbeAndCounter = 0,
        EastChainOverload = 1,
        TrojanCrossover = 2,
        WestRimGhostSiege = 3,
        DeepSouthSubmarine = 4,
        AdaptiveChaosHydra = 5
    }

    // =========================================================================
    // SET TO `AutoProbeAndCounter` FOR AUTOMATIC LIVE ANALYSIS,
    // OR LOCK TO STRATEGIES 1..5 AFTER READING OPPONENT'S Defenders.cs
    // =========================================================================
    private const StrategyMode ActiveStrategy = StrategyMode.AutoProbeAndCounter;

    private const float ProbeFreezeSeconds = 7.5f;   // Time stuck at a node => frozen by trap
    private const float Wave2MaxWaitSeconds = 18.0f; // Max wait before Wave 2 launches anyway
    // =========================================================================

    private readonly Dictionary<int, List<string>> plannedPaths = new Dictionary<int, List<string>>();
    private readonly Dictionary<int, int> pathCursor = new Dictionary<int, int>();
    private readonly Dictionary<int, List<string>> decoyTriggerNodes = new Dictionary<int, List<string>>();
    private readonly Dictionary<int, HashSet<string>> triggeredDecoyNodes = new Dictionary<int, HashSet<string>>();
    private readonly Dictionary<int, string> lastNodeByAgent = new Dictionary<int, string>();
    private readonly Dictionary<int, float> lastProgressTime = new Dictionary<int, float>();
    private readonly Dictionary<int, bool> waitingAtStart = new Dictionary<int, bool>();

    private bool attackersStarted;
    private float attackersStartTime;
    private bool wave2Dispatched;

    public void OnMatchStart(MatchContext context)
    {
        plannedPaths.Clear();
        pathCursor.Clear();
        decoyTriggerNodes.Clear();
        triggeredDecoyNodes.Clear();
        lastNodeByAgent.Clear();
        lastProgressTime.Clear();
        waitingAtStart.Clear();

        attackersStarted = false;
        attackersStartTime = 0f;
        wave2Dispatched = false;

        for (int id = 0; id < 5; id++)
        {
            plannedPaths[id] = new List<string>();
            pathCursor[id] = 0;
            decoyTriggerNodes[id] = new List<string>();
            triggeredDecoyNodes[id] = new HashSet<string>();
            lastProgressTime[id] = 0f;
            waitingAtStart[id] = false;
        }

        switch (ActiveStrategy)
        {
            case StrategyMode.AutoProbeAndCounter:
                ConfigureWave1Probes();
                break;
            case StrategyMode.EastChainOverload:
                ConfigureEastChainOverload();
                break;
            case StrategyMode.TrojanCrossover:
                ConfigureTrojanCrossover();
                break;
            case StrategyMode.WestRimGhostSiege:
                ConfigureWestRimGhostSiege();
                break;
            case StrategyMode.DeepSouthSubmarine:
                ConfigureDeepSouthSubmarine();
                break;
            case StrategyMode.AdaptiveChaosHydra:
                ConfigureAdaptiveChaosHydra();
                break;
        }
    }

    // -------------------------------------------------------------------------
    // AUTO MODE: Wave 1 Probes (Agents 0 & 1) + Hold Wave 2 (Agents 2, 3, 4)
    // -------------------------------------------------------------------------
    private void ConfigureWave1Probes()
    {
        // Agent 0: Fast East probe
        SetPath(0, "1", "2", "3", "4", "7", "44", "41", "42", "39");
        SetDecoyNodes(0, "7", "41");

        // Agent 1: Fast West probe
        SetPath(1, "1", "2", "3", "8", "7", "32", "31", "28", "33", "34", "35", "36", "37", "38", "39");
        SetDecoyNodes(1, "28", "37");

        // Agents 2, 3, 4 wait safely at spawn until probes reveal enemy traps
        for (int id = 2; id < 5; id++)
        {
            waitingAtStart[id] = true;
        }
    }

    private void EvaluateProbesAndDispatchWave2(float now)
    {
        if (wave2Dispatched) return;

        lastNodeByAgent.TryGetValue(0, out string eastNode);
        lastNodeByAgent.TryGetValue(1, out string westNode);

        bool eastFrozen = (now - lastProgressTime[0]) >= ProbeFreezeSeconds;
        bool westFrozen = (now - lastProgressTime[1]) >= ProbeFreezeSeconds;
        bool timedOut = (now - attackersStartTime) >= Wave2MaxWaitSeconds;

        // Wait until at least one probe reveals trap placement or timeout hits
        if (!eastFrozen && !westFrozen && !timedOut) return;

        // 1) East probe died early at 1, 2, 3, 4, or 7 => D_R1-10 trapped the center!
        if (eastFrozen && (eastNode == "1" || eastNode == "2" || eastNode == "3" || eastNode == "4" || eastNode == "7"))
        {
            DispatchWave2_DeepSouthSubmarine();
        }
        // 2) East probe reached 41 but died at 42 => Classic 42 min-cut camp!
        else if (eastFrozen && eastNode == "42")
        {
            DispatchWave2_TrojanCrossover();
        }
        // 3) East probe died at 44 or 41 while West is still alive/advancing => West Rim Siege!
        else if (eastFrozen && (eastNode == "44" || eastNode == "41") && !westFrozen)
        {
            DispatchWave2_WestRimSiege();
        }
        // 4) West probe died on West while East is alive => Overload East!
        else if (westFrozen && !eastFrozen)
        {
            DispatchWave2_EastChainFinish();
        }
        // 5) Fallback / timeout / both frozen => Trojan Crossover splits 40->38 & 31->28->38
        else
        {
            DispatchWave2_TrojanCrossover();
        }

        for (int id = 2; id < 5; id++)
        {
            waitingAtStart[id] = false;
        }
        wave2Dispatched = true;
    }

    private void DispatchWave2_DeepSouthSubmarine()
    {
        SetPath(2, "1", "2", "3", "8", "9", "13", "14", "16", "17", "18", "19", "20", "21", "25", "26", "28", "33", "34", "35", "36", "37", "38", "39");
        SetPath(3, "1", "2", "3", "10", "11", "13", "14", "16", "17", "18", "19", "20", "21", "25", "26", "28", "33", "40", "41", "42", "39");
        SetPath(4, "1", "2", "3", "8", "9", "13", "14", "16", "17", "18", "19", "20", "24", "30", "28", "33", "34", "35", "36", "37", "43", "42", "39");

        SetDecoyNodes(2, "28", "37");
        SetDecoyNodes(3, "40", "41");
        SetDecoyNodes(4, "36", "43");
    }

    private void DispatchWave2_TrojanCrossover()
    {
        SetPath(2, "1", "2", "3", "4", "7", "44", "41", "40", "33", "34", "35", "36", "37", "38", "39");
        SetPath(3, "1", "2", "3", "8", "7", "32", "31", "28", "33", "40", "41", "42", "39");
        SetPath(4, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "38", "39");

        SetDecoyNodes(2, "41", "37");
        SetDecoyNodes(3, "40", "41");
        SetDecoyNodes(4, "35", "37");
    }

    private void DispatchWave2_WestRimSiege()
    {
        SetPath(2, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "38", "39");
        SetPath(3, "1", "2", "3", "8", "7", "32", "45", "24", "30", "28", "33", "34", "35", "36", "37", "38", "39");
        SetPath(4, "1", "2", "3", "4", "7", "32", "45", "24", "25", "26", "28", "33", "34", "35", "36", "37", "43", "42", "39");

        SetDecoyNodes(2, "35", "37");
        SetDecoyNodes(3, "37");
        SetDecoyNodes(4, "43");
    }

    private void DispatchWave2_EastChainFinish()
    {
        SetPath(2, "1", "2", "3", "4", "7", "44", "41", "42", "39");
        SetPath(3, "1", "2", "3", "10", "9", "8", "7", "44", "41", "42", "39");
        SetPath(4, "1", "2", "3", "10", "11", "13", "9", "8", "7", "44", "41", "42", "39");

        SetDecoyNodes(2, "4", "41");
        SetDecoyNodes(3, "44", "41");
        SetDecoyNodes(4, "41");
    }

    // -------------------------------------------------------------------------
    // ALL 5 STANDALONE STRATEGIES (For manual lock after viewing Defenders.cs)
    // -------------------------------------------------------------------------
    private void ConfigureEastChainOverload()
    {
        SetPath(0, "1", "2", "3", "4", "7", "44", "41", "42", "39");
        SetPath(1, "1", "2", "3", "4", "7", "44", "41", "42", "39");
        SetPath(2, "1", "2", "3", "8", "7", "44", "41", "42", "39");
        SetPath(3, "1", "2", "3", "10", "9", "8", "7", "44", "41", "42", "39");
        SetPath(4, "1", "2", "3", "10", "11", "13", "9", "8", "7", "44", "41", "42", "39");

        SetDecoyNodes(0, "2", "41");
        SetDecoyNodes(1, "4", "41");
        SetDecoyNodes(2, "7", "41");
        SetDecoyNodes(3, "44", "41");
        SetDecoyNodes(4, "41");
    }

    private void ConfigureTrojanCrossover()
    {
        SetPath(0, "1", "2", "3", "4", "7", "44", "41", "40", "33", "34", "35", "36", "37", "38", "39");
        SetPath(1, "1", "2", "3", "8", "7", "44", "41", "40", "33", "34", "35", "36", "37", "38", "39");
        SetPath(2, "1", "2", "3", "4", "7", "44", "41", "42", "39");
        SetPath(3, "1", "2", "3", "8", "7", "32", "31", "28", "33", "40", "41", "42", "39");
        SetPath(4, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "38", "39");

        SetDecoyNodes(0, "4", "37");
        SetDecoyNodes(1, "7", "37");
        SetDecoyNodes(2, "41");
        SetDecoyNodes(3, "40", "41");
        SetDecoyNodes(4, "28", "37");
    }

    private void ConfigureWestRimGhostSiege()
    {
        SetPath(0, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "38", "39");
        SetPath(1, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "38", "39");
        SetPath(2, "1", "2", "3", "8", "7", "32", "45", "24", "30", "28", "33", "34", "35", "36", "37", "38", "39");
        SetPath(3, "1", "2", "3", "8", "7", "32", "31", "28", "33", "40", "41", "42", "39");
        SetPath(4, "1", "2", "3", "4", "7", "32", "45", "24", "25", "26", "28", "33", "34", "35", "36", "37", "43", "42", "39");

        SetDecoyNodes(0, "28", "37");
        SetDecoyNodes(1, "35", "37");
        SetDecoyNodes(2, "37");
        SetDecoyNodes(3, "40", "41");
        SetDecoyNodes(4, "43");
    }

    private void ConfigureDeepSouthSubmarine()
    {
        SetPath(0, "1", "2", "3", "4", "7", "44", "41", "42", "39");
        SetPath(1, "1", "2", "3", "4", "7", "44", "41", "42", "39");
        SetPath(2, "1", "2", "3", "8", "9", "13", "14", "16", "17", "18", "19", "20", "21", "25", "26", "28", "33", "34", "35", "36", "37", "38", "39");
        SetPath(3, "1", "2", "3", "10", "11", "13", "14", "16", "17", "18", "19", "20", "21", "25", "26", "28", "33", "40", "41", "42", "39");
        SetPath(4, "1", "2", "3", "8", "9", "13", "14", "16", "17", "18", "19", "20", "24", "30", "28", "33", "34", "35", "36", "37", "43", "42", "39");

        SetDecoyNodes(0, "3", "41");
        SetDecoyNodes(1, "41");
        SetDecoyNodes(2, "28", "37");
        SetDecoyNodes(3, "40", "41");
        SetDecoyNodes(4, "36", "43");
    }

    private void ConfigureAdaptiveChaosHydra()
    {
        SetPath(0, "1", "2", "3", "4", "7", "44", "41", "42", "39");
        SetPath(1, "1", "2", "3", "8", "7", "44", "41", "40", "33", "34", "35", "36", "37", "38", "39");
        SetPath(2, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "38", "39");
        SetPath(3, "1", "2", "3", "8", "7", "32", "45", "24", "30", "28", "33", "40", "41", "42", "39");
        SetPath(4, "1", "2", "3", "10", "11", "13", "9", "8", "7", "32", "31", "28", "33", "34", "35", "36", "37", "43", "42", "39");

        SetDecoyNodes(0, "7", "41");
        SetDecoyNodes(1, "44", "37");
        SetDecoyNodes(2, "35", "37");
        SetDecoyNodes(3, "40", "41");
        SetDecoyNodes(4, "36", "43");
    }

    protected void SetPath(int agentId, params string[] nodeIds)
    {
        plannedPaths[agentId] = new List<string>(nodeIds);
        pathCursor[agentId] = 0;
    }

    protected void SetDecoyNode(int agentId, string nodeId)
    {
        decoyTriggerNodes[agentId] = new List<string> { nodeId };
    }

    protected void SetDecoyNodes(int agentId, params string[] nodeIds)
    {
        decoyTriggerNodes[agentId] = new List<string>(nodeIds);
    }

    /// <summary>
    /// Used by the simulation engine so a launched decoy follows the attacker's planned path for 2 nodes.
    /// </summary>
    public string PeekNextNodeId(int agentId, string fromNodeId)
    {
        if (!plannedPaths.TryGetValue(agentId, out var path) || path.Count == 0) return string.Empty;

        int startSearch = pathCursor.TryGetValue(agentId, out int cur) ? Mathf.Max(0, cur) : 0;
        int idx = path.IndexOf(fromNodeId, startSearch);
        if (idx < 0) idx = path.IndexOf(fromNodeId);

        if (idx >= 0 && idx + 1 < path.Count)
            return path[idx + 1];

        return string.Empty;
    }

    public AttackerAction DecideAction(AgentSnapshot self, MatchContext context)
    {
        float now = Time.time;

        if (!attackersStarted)
        {
            attackersStarted = true;
            attackersStartTime = now;
            for (int id = 0; id < 5; id++)
            {
                lastProgressTime[id] = now;
            }
        }

        if (!lastNodeByAgent.TryGetValue(self.agentId, out string prevNode) || prevNode != self.currentNodeId)
        {
            lastProgressTime[self.agentId] = now;
        }
        lastNodeByAgent[self.agentId] = self.currentNodeId;

        if (ActiveStrategy == StrategyMode.AutoProbeAndCounter)
        {
            EvaluateProbesAndDispatchWave2(now);
            if (waitingAtStart[self.agentId])
            {
                return AttackerAction.Move(MoveDirection.None, false);
            }
        }

        MoveDirection chosenDir = MoveDirection.None;
        if (plannedPaths.TryGetValue(self.agentId, out var path) && path.Count > 0)
        {
            int idx = pathCursor[self.agentId];

            if (idx + 1 < path.Count && self.currentNodeId == path[idx + 1])
            {
                idx++;
                pathCursor[self.agentId] = idx;
            }
            else if (idx >= path.Count || path[idx] != self.currentNodeId)
            {
                int found = path.IndexOf(self.currentNodeId);
                if (found >= 0)
                {
                    idx = found;
                    pathCursor[self.agentId] = idx;
                }
            }

            if (idx + 1 < path.Count)
            {
                chosenDir = self.GetDirectionToNeighbor(path[idx + 1]);
            }
        }

        bool useDecoy = false;
        if (self.decoysRemaining > 0 && decoyTriggerNodes.TryGetValue(self.agentId, out var triggers))
        {
            var usedHere = triggeredDecoyNodes[self.agentId];
            if (triggers.Contains(self.currentNodeId) && !usedHere.Contains(self.currentNodeId))
            {
                useDecoy = true;
                usedHere.Add(self.currentNodeId);
            }
        }

        return AttackerAction.Move(chosenDir, useDecoy);
    }

    private MoveDirection ChooseDirectionTowardVault(AgentSnapshot self, Vector2 vaultPos)
    {
        lastNodeByAgent.TryGetValue(self.agentId, out string previousNode);

        Vector2 toVault = (vaultPos - self.position).normalized;
        MoveDirection bestDir = MoveDirection.None;
        float bestScore = float.NegativeInfinity;

        EvaluateCandidate(self.canGoUp, self.upNodeId, MoveDirection.Up, Vector2.up, toVault, previousNode, ref bestDir, ref bestScore);
        EvaluateCandidate(self.canGoDown, self.downNodeId, MoveDirection.Down, Vector2.down, toVault, previousNode, ref bestDir, ref bestScore);
        EvaluateCandidate(self.canGoLeft, self.leftNodeId, MoveDirection.Left, Vector2.left, toVault, previousNode, ref bestDir, ref bestScore);
        EvaluateCandidate(self.canGoRight, self.rightNodeId, MoveDirection.Right, Vector2.right, toVault, previousNode, ref bestDir, ref bestScore);

        return bestDir;
    }

    private void EvaluateCandidate(
        bool canGo,
        string neighborId,
        MoveDirection dir,
        Vector2 dirVector,
        Vector2 toVault,
        string previousNode,
        ref MoveDirection bestDir,
        ref float bestScore)
    {
        if (!canGo) return;

        float score = Vector2.Dot(dirVector, toVault);
        if (!string.IsNullOrEmpty(previousNode) && neighborId == previousNode)
            score -= 2.5f;

        if (score > bestScore)
        {
            bestScore = score;
            bestDir = dir;
        }
    }
}

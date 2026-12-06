using System.Collections.Generic;
using UnityEngine;
using HeistSim.Core;

/// <summary>
/// PLAYER-EDITABLE SCRIPT: ATTACKERS STRATEGY (5 HEAVILY OPTIMIZED ANTI-AI PLAYBOOKS)
/// -----------------------------------------------------------------------------------
/// Designed specifically against AI Defenders on the 45-node Surface + D_L/D_R Underground map.
/// Select any of the 5 strategies via `activeStrategy` below (or in the Unity Inspector):
///
///   1. S1_StaggeredSpearBlitz   : Wave-staggered 8-hop dagger (7->44->41->42->39). Touches ONLY 4 underground spots
///                                 (D_R8, D_L10, D_L9, D_L8); conserves trailing decoys directly onto 41/42/39.
///   2. S2_PhantomLoopFakeout    : 1-man loud East bait (Agent 0) + staggered 4-man dual backdoor via Forest Rim (38)
///                                 and Park Crossover (37->43->42->39), beating predictive/reactive Defender AIs.
///   3. S3_GhostUndercutBypass   : Deep southern undercut (16-17-18-19-20 -> Half Construction outer edge -> 28->33),
///                                 bypassing 4/7/8/32/44 completely and splitting 38 vs 42 at node 33.
///   4. S4_ZeroDR_TriLaneSwarm   : 100% D_R-bypass past node 7 (7->32->31->28->33), bursting all 3 North Vault lanes
///                                 (40->41->42, 34..37->43->42, and 34..38) simultaneously.
///   5. S5_HiveMindProbeAndPivot : DEFAULT. Combines wave stagger, shared safe-node intel, triple live freeze-pivots
///                                 (at 7, 33, and 37), and Vault-door decoy dumping.
/// </summary>
public class Attackers : MonoBehaviour
{
    public enum AttackStrategy
    {
        S1_StaggeredSpearBlitz,
        S2_PhantomLoopFakeout,
        S3_GhostUndercutBypass,
        S4_ZeroDR_TriLaneSwarm,
        S5_HiveMindProbeAndPivot
    }

    [Header("Select Strategy (1-5)")]
    public AttackStrategy activeStrategy = AttackStrategy.S5_HiveMindProbeAndPivot;

    [Header("Anti-AI Timing & Pivot Tuning")]
    [Tooltip("Seconds an agent stays frozen/stalled on a forward node before teammates pivot around it.")]
    public float freezeStallThresholdSeconds = 3.5f;

    [Tooltip("Cooldown between consecutive Vault-door decoy dumps so 60Hz ticks never double-fire one decoy cycle.")]
    public float vaultDecoyRefireCooldownSeconds = 2.5f;

    private readonly Dictionary<int, List<string>> plannedPaths = new Dictionary<int, List<string>>();
    private readonly Dictionary<int, int> pathCursor = new Dictionary<int, int>();
    private readonly Dictionary<int, List<string>> decoyTriggerNodes = new Dictionary<int, List<string>>();
    private readonly Dictionary<int, HashSet<string>> firedDecoyNodesByAgent = new Dictionary<int, HashSet<string>>();
    private readonly Dictionary<int, string> lastNodeByAgent = new Dictionary<int, string>();
    private readonly Dictionary<int, float> lastNodeChangeTimeByAgent = new Dictionary<int, float>();
    private readonly Dictionary<int, float> lastDecoyFireTimeByAgent = new Dictionary<int, float>();
    private readonly Dictionary<int, float> staggerDelaySeconds = new Dictionary<int, float>();
    private readonly Dictionary<int, HashSet<string>> pivotedNodesByAgent = new Dictionary<int, HashSet<string>>();
    private readonly HashSet<string> confirmedSafeNodes = new HashSet<string>();

    private float firstActionTime = -1f;

    public void OnMatchStart(MatchContext context)
    {
        plannedPaths.Clear();
        pathCursor.Clear();
        decoyTriggerNodes.Clear();
        firedDecoyNodesByAgent.Clear();
        lastNodeByAgent.Clear();
        lastNodeChangeTimeByAgent.Clear();
        lastDecoyFireTimeByAgent.Clear();
        staggerDelaySeconds.Clear();
        pivotedNodesByAgent.Clear();
        confirmedSafeNodes.Clear();

        firstActionTime = -1f;
        confirmedSafeNodes.Add("1");

        for (int id = 0; id < 5; id++)
        {
            plannedPaths[id] = new List<string>();
            pathCursor[id] = 0;
            decoyTriggerNodes[id] = new List<string>();
            firedDecoyNodesByAgent[id] = new HashSet<string>();
            staggerDelaySeconds[id] = 0f;
            pivotedNodesByAgent[id] = new HashSet<string>();
        }

        ApplyStrategy(activeStrategy);
    }

    private void ApplyStrategy(AttackStrategy strategy)
    {
        switch (strategy)
        {
            case AttackStrategy.S1_StaggeredSpearBlitz:
                // Out-of-box: Staggered waves prevent simultaneous hits & save trailing decoys strictly for 41/42/39.
                // Touches ONLY 4 underground nodes across the entire map: D_R8 (44), D_L10 (41), D_L9 (42), D_L8 (39).
                for (int id = 0; id < 5; id++)
                {
                    SetPath(id, "1", "2", "3", "4", "7", "44", "41", "42", "39");
                    staggerDelaySeconds[id] = id * 2.0f; // 0s, 2s, 4s, 6s, 8s
                }
                SetDecoyNodes(0, "7", "44");   // Wave 1 clears D_R8 (44) & D_L10 (41)
                SetDecoyNodes(1, "44", "41");  // Wave 2 clears D_L10 (41) & D_L9 (42)
                SetDecoyNodes(2, "41", "42");  // Wave 3+ dump untouched decoys on 42 & 39 (D_L8)
                SetDecoyNodes(3, "41", "42");
                SetDecoyNodes(4, "42");
                break;

            case AttackStrategy.S2_PhantomLoopFakeout:
                // Out-of-box: Agent 0 loud-baits East (44->41->42); Agents 1-4 bypass D_R via 7->32->28->33->34..37
                // and split at node 37 between backdoor 38 (D_L7) and upper-park crossover 43->42 (dodges D_L10/11).
                SetPath(0, "1", "2", "3", "4", "7", "44", "41", "42", "39");
                SetPath(1, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "38", "39");
                SetPath(2, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "38", "39");
                SetPath(3, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "43", "42", "39");
                SetPath(4, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "43", "42", "39");

                staggerDelaySeconds[0] = 0f;
                staggerDelaySeconds[1] = 1.5f;
                staggerDelaySeconds[2] = 3.5f;
                staggerDelaySeconds[3] = 2.0f;
                staggerDelaySeconds[4] = 4.5f;

                SetDecoyNodes(0, "7", "44");   // Bait & soak East traps
                SetDecoyNodes(1, "32", "33");  // Clear D_L23/21 (31/28) & D_L14/13 (34/35)
                SetDecoyNodes(2, "37", "38");  // Clear D_L7 (38) & D_L8 (39)
                SetDecoyNodes(3, "35", "37");  // Clear D_L5/6 & 43
                SetDecoyNodes(4, "43", "42");  // Clear D_L9 (42) & D_L8 (39)
                break;

            case AttackStrategy.S3_GhostUndercutBypass:
                // Out-of-box: Completely abandons central core (4, 7, 8, 32, 44, 45). Uses southern Ghost Bridge
                // (16-17-18-19-20) and outer Half Construction skirt (21->25->26->28), splitting 38 vs 42 at node 33.
                for (int id = 0; id < 3; id++)
                {
                    SetPath(id, "1", "2", "3", "10", "11", "13", "14", "16", "17", "18", "19", "20", "21", "25", "26", "28", "33", "40", "41", "42", "39");
                    staggerDelaySeconds[id] = id * 2.0f;
                }
                for (int id = 3; id < 5; id++)
                {
                    SetPath(id, "1", "2", "3", "10", "11", "13", "14", "16", "17", "18", "19", "20", "21", "25", "26", "28", "33", "34", "35", "36", "37", "38", "39");
                    staggerDelaySeconds[id] = (id - 3) * 2.5f + 1.0f;
                }
                SetDecoyNodes(0, "11", "14");  // Scans D_R14/16/13 (13, 14, 16)
                SetDecoyNodes(1, "26", "40");  // Scans D_L21 (28) & D_L10/9 (41, 42)
                SetDecoyNodes(2, "41", "42");  // Clears D_L9/8 (42, 39)
                SetDecoyNodes(3, "28", "34");  // Clears D_L15/13 (33, 35)
                SetDecoyNodes(4, "37", "38");  // Clears D_L7/8 (38, 39)
                break;

            case AttackStrategy.S4_ZeroDR_TriLaneSwarm:
                // Out-of-box: Exploits Island 2's boundary — after node 7, 0% of D_R nodes can touch any attacker.
                // Surges 7->32->31->28->33, then fans out across ALL 3 northern approaches simultaneously:
                //   Lane A (0,1): Forest South Rim (40->41->42->39)
                //   Lane B (2,3): Park Crossover   (34..37->43->42->39)
                //   Lane C (4)  : Upper Rim 38     (34..37->38->39)
                SetPath(0, "1", "2", "3", "4", "7", "32", "31", "28", "33", "40", "41", "42", "39");
                SetPath(1, "1", "2", "3", "4", "7", "32", "31", "28", "33", "40", "41", "42", "39");
                SetPath(2, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "43", "42", "39");
                SetPath(3, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "43", "42", "39");
                SetPath(4, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "38", "39");

                staggerDelaySeconds[0] = 0f;
                staggerDelaySeconds[1] = 2.0f;
                staggerDelaySeconds[2] = 0.5f;
                staggerDelaySeconds[3] = 2.5f;
                staggerDelaySeconds[4] = 4.0f;

                SetDecoyNodes(0, "7", "40");   // Clears D_L23/22 (32/31) & D_L10/9 (41/42)
                SetDecoyNodes(1, "41", "42");  // Clears D_L9/8 (42/39)
                SetDecoyNodes(2, "32", "34");  // Clears D_L21/16 (28) & D_L13 (35)
                SetDecoyNodes(3, "43", "42");  // Clears D_L9/8 (42/39)
                SetDecoyNodes(4, "37", "38");  // Clears D_L7/8 (38/39)
                break;

            case AttackStrategy.S5_HiveMindProbeAndPivot:
                // DEFAULT — Beats any unknown/AI Defender setup via multi-lane wave stagger + safe-node decoy sharing
                // + triple automatic freeze-pivot hooks (at nodes 7, 33, and 37) + Vault decoy dumping:
                //   0, 1: East Spear      (7->44->41->42->39)
                //   2   : Forest Shortcut (7->32->31->28->33->40->41->42->39)
                //   3   : Upper Rim 38    (7->32->31->28->33->34->35->36->37->38->39)
                //   4   : Adaptive Finisher (6.5s delay; reinforces East if 41 cleared, else pivots West & checks 37->43->42!)
                SetPath(0, "1", "2", "3", "4", "7", "44", "41", "42", "39");
                SetPath(1, "1", "2", "3", "4", "7", "44", "41", "42", "39");
                SetPath(2, "1", "2", "3", "4", "7", "32", "31", "28", "33", "40", "41", "42", "39");
                SetPath(3, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "38", "39");
                SetPath(4, "1", "2", "3", "4", "7", "44", "41", "42", "39");

                staggerDelaySeconds[0] = 0f;
                staggerDelaySeconds[1] = 2.0f;
                staggerDelaySeconds[2] = 0f;
                staggerDelaySeconds[3] = 1.5f;
                staggerDelaySeconds[4] = 6.5f;

                SetDecoyNodes(0, "7", "44");
                SetDecoyNodes(1, "41", "42");
                SetDecoyNodes(2, "32", "40");
                SetDecoyNodes(3, "35", "38");
                SetDecoyNodes(4, "42");
                break;
        }
    }

    protected void SetPath(int agentId, params string[] nodeIds)
    {
        plannedPaths[agentId] = new List<string>(nodeIds);
        pathCursor[agentId] = 0;
    }

    protected void SetDecoyNode(int agentId, string nodeId)
    {
        decoyTriggerNodes[agentId] = string.IsNullOrEmpty(nodeId)
            ? new List<string>()
            : new List<string> { nodeId };
    }

    protected void SetDecoyNodes(int agentId, params string[] nodeIds)
    {
        decoyTriggerNodes[agentId] = new List<string>(nodeIds);
    }

    /// <summary>
    /// Forward-cursor lookup so decoys always scan the next 2 nodes along the agent's active/pivoted route.
    /// </summary>
    public string PeekNextNodeId(int agentId, string fromNodeId)
    {
        if (!plannedPaths.TryGetValue(agentId, out var path) || path.Count == 0) return string.Empty;

        int startSearch = pathCursor.TryGetValue(agentId, out int cur) ? cur : 0;
        if (startSearch < 0 || startSearch >= path.Count) startSearch = 0;

        int idx = path.IndexOf(fromNodeId, startSearch);
        if (idx < 0) idx = path.IndexOf(fromNodeId);
        if (idx >= 0 && idx + 1 < path.Count)
            return path[idx + 1];
        return string.Empty;
    }

    public AttackerAction DecideAction(AgentSnapshot self, MatchContext context)
    {
        float now = Time.time;
        if (firstActionTime < 0f)
        {
            firstActionTime = now;
        }

        // Intentional wave-stagger hold at spawn "1" (does not count as a trap stall)
        if (self.currentNodeId == "1" &&
            staggerDelaySeconds.TryGetValue(self.agentId, out float delay) &&
            now - firstActionTime < delay)
        {
            lastNodeByAgent[self.agentId] = "1";
            lastNodeChangeTimeByAgent[self.agentId] = now;
            return AttackerAction.Move(MoveDirection.None, false);
        }

        if (!lastNodeByAgent.TryGetValue(self.agentId, out string prevNode) || prevNode != self.currentNodeId)
        {
            lastNodeByAgent[self.agentId] = self.currentNodeId;
            lastNodeChangeTimeByAgent[self.agentId] = now;
            if (!string.IsNullOrEmpty(self.currentNodeId))
            {
                confirmedSafeNodes.Add(self.currentNodeId);
            }
        }

        if (plannedPaths.TryGetValue(self.agentId, out var path) && path.Count > 0)
        {
            int idx = pathCursor.TryGetValue(self.agentId, out int cur) ? cur : 0;
            if (idx + 1 < path.Count && self.currentNodeId == path[idx + 1])
            {
                idx++;
                pathCursor[self.agentId] = idx;
            }
            else if (idx < path.Count && self.currentNodeId != path[idx])
            {
                int found = path.IndexOf(self.currentNodeId, idx);
                if (found < 0) found = path.IndexOf(self.currentNodeId);
                if (found >= 0)
                {
                    idx = found;
                    pathCursor[self.agentId] = idx;
                }
            }

            TryAdaptiveReroute(self, path, idx, now);
        }

        MoveDirection chosenDir = MoveDirection.None;
        string nextNodeId = string.Empty;
        if (plannedPaths.TryGetValue(self.agentId, out path) && path.Count > 0)
        {
            int idx = pathCursor[self.agentId];
            if (idx >= 0 && idx + 1 < path.Count)
            {
                nextNodeId = path[idx + 1];
                chosenDir = self.GetDirectionToNeighbor(nextNodeId);
            }
        }

        bool useDecoy = ShouldLaunchDecoy(self, nextNodeId, now);
        return AttackerAction.Move(chosenDir, useDecoy);
    }

    private bool ShouldLaunchDecoy(AgentSnapshot self, string nextNodeId, float now)
    {
        if (self.decoysRemaining <= 0 || string.IsNullOrEmpty(self.currentNodeId))
            return false;

        if (!firedDecoyNodesByAgent.TryGetValue(self.agentId, out var firedSet))
        {
            firedSet = new HashSet<string>();
            firedDecoyNodesByAgent[self.agentId] = firedSet;
        }

        // At the Vault doorstep (42 or 38 -> 39), dump ALL remaining decoys onto 39 safely (cooldown-guarded).
        if (nextNodeId == "39")
        {
            if (!lastDecoyFireTimeByAgent.TryGetValue(self.agentId, out float lastFire) ||
                now - lastFire >= vaultDecoyRefireCooldownSeconds)
            {
                lastDecoyFireTimeByAgent[self.agentId] = now;
                firedSet.Add(self.currentNodeId);
                return true;
            }
            return false;
        }

        if (firedSet.Contains(self.currentNodeId))
            return false;

        if (decoyTriggerNodes.TryGetValue(self.agentId, out var triggers) && triggers.Contains(self.currentNodeId))
        {
            // Conserve decoy if a teammate has already walked safely onto the immediate next node
            if (!string.IsNullOrEmpty(nextNodeId) && confirmedSafeNodes.Contains(nextNodeId))
                return false;

            lastDecoyFireTimeByAgent[self.agentId] = now;
            firedSet.Add(self.currentNodeId);
            return true;
        }

        return false;
    }

    private void TryAdaptiveReroute(AgentSnapshot self, List<string> path, int idx, float now)
    {
        if (idx + 1 >= path.Count || string.IsNullOrEmpty(self.currentNodeId))
            return;

        if (!pivotedNodesByAgent.TryGetValue(self.agentId, out var pivotedSet))
        {
            pivotedSet = new HashSet<string>();
            pivotedNodesByAgent[self.agentId] = pivotedSet;
        }
        if (pivotedSet.Contains(self.currentNodeId))
            return;

        string cur = self.currentNodeId;
        string nextId = path[idx + 1];

        // 1. Structural safety fallback: if "44" is absent in Unity scene, redirect cleanly onto Forest Shortcut
        if (cur == "7" && nextId == "44" && self.GetDirectionToNeighbor("44") == MoveDirection.None)
        {
            PivotAtSeven(self.agentId, useUpperRim38: false);
            return;
        }

        if (activeStrategy != AttackStrategy.S5_HiveMindProbeAndPivot)
            return;

        // Hook A (Node 7): Agent 4 (or 1) only commits East if 41 isn't stalled/blocked; otherwise swaps to 38 Backdoor
        if (cur == "7" && nextId == "44" && self.agentId != 0)
        {
            bool eastCleared = confirmedSafeNodes.Contains("41") || confirmedSafeNodes.Contains("42");
            bool stalled44 = !eastCleared && IsAnyAgentStalledOnOrHeadingTo("44", now, self.agentId);
            bool stalled41 = !confirmedSafeNodes.Contains("42") && IsAnyAgentStalledOnOrHeadingTo("41", now, self.agentId);

            if (stalled44 || stalled41 || (self.agentId == 4 && !confirmedSafeNodes.Contains("44")))
            {
                PivotAtSeven(self.agentId, useUpperRim38: true);
            }
        }
        // Hook B (Node 33): If 41 (D_L10) or 42 (D_L9) is stalling East OR 44 already stopped East, pivot onto 34..38!
        else if (cur == "33" && nextId == "40" && self.agentId == 2)
        {
            bool gateStalled = (!confirmedSafeNodes.Contains("42") && IsAnyAgentStalledOnOrHeadingTo("41", now, self.agentId)) ||
                               (!confirmedSafeNodes.Contains("39") && IsAnyAgentStalledOnOrHeadingTo("42", now, self.agentId)) ||
                               (!confirmedSafeNodes.Contains("41") && IsAnyAgentStalledOnOrHeadingTo("44", now, self.agentId));
            if (gateStalled)
            {
                SetPath(self.agentId, "33", "34", "35", "36", "37", "38", "39");
                SetDecoyNodes(self.agentId, "35", "37");
                pivotedSet.Add("33");
            }
        }
        // Hook C (Node 37): If 38 (D_L7) stalled a teammate, trailing agent switches to 37->43->42->39!
        else if (cur == "37" && nextId == "38" && self.agentId != 3)
        {
            if (!confirmedSafeNodes.Contains("39") && IsAnyAgentStalledOnOrHeadingTo("38", now, self.agentId))
            {
                SetPath(self.agentId, "37", "43", "42", "39");
                SetDecoyNodes(self.agentId, "43", "42");
                pivotedSet.Add("37");
            }
        }
        // Hook D (Node 3): Emergency fallback if node 4 itself blocks lead agents
        else if (cur == "3" && nextId == "4" && self.agentId >= 2)
        {
            if (!confirmedSafeNodes.Contains("7") && IsAnyAgentStalledOnOrHeadingTo("4", now, self.agentId))
            {
                SetPath(self.agentId, "3", "8", "7", "32", "31", "28", "33", "34", "35", "36", "37", "38", "39");
                SetDecoyNodes(self.agentId, "8", "37");
                pivotedSet.Add("3");
            }
        }
    }

    private void PivotAtSeven(int agentId, bool useUpperRim38)
    {
        if (useUpperRim38)
        {
            SetPath(agentId, "7", "32", "31", "28", "33", "34", "35", "36", "37", "38", "39");
            SetDecoyNodes(agentId, "28", "37");
        }
        else
        {
            SetPath(agentId, "7", "32", "31", "28", "33", "40", "41", "42", "39");
            SetDecoyNodes(agentId, "32", "42");
        }
        if (pivotedNodesByAgent.TryGetValue(agentId, out var pset))
        {
            pset.Add("7");
        }
    }

    private bool IsAnyAgentStalledOnOrHeadingTo(string nodeId, float now, int excludeAgentId)
    {
        foreach (var kv in lastNodeByAgent)
        {
            if (kv.Key == excludeAgentId) continue;
            if (!lastNodeChangeTimeByAgent.TryGetValue(kv.Key, out float enteredAt)) continue;
            if (now - enteredAt < freezeStallThresholdSeconds) continue;

            if (kv.Value == nodeId)
                return true;

            if (plannedPaths.TryGetValue(kv.Key, out var p) &&
                pathCursor.TryGetValue(kv.Key, out int c) &&
                c + 1 < p.Count &&
                p[c + 1] == nodeId)
            {
                return true;
            }
        }
        return false;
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

using System.Collections.Generic;
using UnityEngine;
using HeistSim.Core;

/// <summary>
/// PLAYER-EDITABLE SCRIPT: ATTACKERS STRATEGY
/// </summary>
public class Attackers : MonoBehaviour
{
    private readonly Dictionary<int, List<string>> plannedPaths = new Dictionary<int, List<string>>();
    private readonly Dictionary<int, int> pathCursor = new Dictionary<int, int>();
    private readonly Dictionary<int, string> primaryDecoyNodes = new Dictionary<int, string>();
    private readonly Dictionary<int, string> earlyDecoyNodes = new Dictionary<int, string>();
    private readonly Dictionary<int, int> initialDecoysByAgent = new Dictionary<int, int>();
    private readonly Dictionary<int, HashSet<string>> triggeredDecoyNodes = new Dictionary<int, HashSet<string>>();
    private readonly Dictionary<int, string> lastNodeByAgent = new Dictionary<int, string>();

    public void OnMatchStart(MatchContext context)
    {
        plannedPaths.Clear();
        pathCursor.Clear();
        primaryDecoyNodes.Clear();
        earlyDecoyNodes.Clear();
        initialDecoysByAgent.Clear();
        triggeredDecoyNodes.Clear();
        lastNodeByAgent.Clear();

        for (int id = 0; id < 5; id++)
        {
            plannedPaths[id] = new List<string>();
            pathCursor[id] = 0;
            triggeredDecoyNodes[id] = new HashSet<string>();
        }

        // Attacker 0: Fastest 8-hop express vanguard (clears 7/44 early)
        SetPath(0, "1", "2", "3", "4", "7", "44", "41", "42", "39");
        SetDecoyStrategy(0, primaryNodeId: "4", secondDecoyNodeId: "41");

        // Attacker 1: Fastest 8-hop express finisher (clears 42/39 at Vault door)
        SetPath(1, "1", "2", "3", "4", "7", "44", "41", "42", "39");
        SetDecoyStrategy(1, primaryNodeId: "41", secondDecoyNodeId: "7");

        // Attacker 2: Mid-Beach backdoor via 43 -> 42 -> 39 (bypasses 44 & 41)
        SetPath(2, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "43", "42", "39");
        SetDecoyStrategy(2, primaryNodeId: "43", secondDecoyNodeId: "31");

        // Attacker 3: Construction route -> top 38 -> 39 entrance (clears 37/38)
        SetPath(3, "1", "2", "3", "8", "7", "32", "45", "24", "25", "26", "28", "33", "34", "35", "36", "37", "38", "39");
        SetDecoyStrategy(3, primaryNodeId: "36", secondDecoyNodeId: "28");

        // Attacker 4: Deep outer flank bypassing 4, 7, 8, 32, 44, 41, 42 (clears 38/39)
        SetPath(4, "1", "2", "3", "10", "11", "13", "14", "16", "17", "18", "19", "20", "21", "25", "26", "28", "33", "34", "35", "36", "37", "38", "39");
        SetDecoyStrategy(4, primaryNodeId: "37", secondDecoyNodeId: "28");
    }

    protected void SetPath(int agentId, params string[] nodeIds)
    {
        plannedPaths[agentId] = new List<string>(nodeIds);
        pathCursor[agentId] = 0;
    }

    protected void SetDecoyNode(int agentId, string nodeId)
    {
        primaryDecoyNodes[agentId] = nodeId;
    }

    protected void SetDecoyStrategy(int agentId, string primaryNodeId, string secondDecoyNodeId = null)
    {
        primaryDecoyNodes[agentId] = primaryNodeId;
        if (!string.IsNullOrEmpty(secondDecoyNodeId))
        {
            earlyDecoyNodes[agentId] = secondDecoyNodeId;
        }
    }

    /// <summary>
    /// Used by the simulation engine so a launched decoy follows the attacker's planned path for 2 nodes.
    /// </summary>
    public string PeekNextNodeId(int agentId, string fromNodeId)
    {
        if (!plannedPaths.TryGetValue(agentId, out var path) || path.Count == 0) return string.Empty;
        int idx = path.IndexOf(fromNodeId);
        if (idx >= 0 && idx + 1 < path.Count)
            return path[idx + 1];
        return string.Empty;
    }

    public AttackerAction DecideAction(AgentSnapshot self, MatchContext context)
    {
        if (!initialDecoysByAgent.ContainsKey(self.agentId))
        {
            initialDecoysByAgent[self.agentId] = self.decoysRemaining;
        }

        MoveDirection chosenDir = MoveDirection.None;

        // 1. Follow explicit node-by-node path
        if (plannedPaths.TryGetValue(self.agentId, out var path) && path.Count > 0)
        {
            int idx = path.IndexOf(self.currentNodeId);
            if (idx >= 0 && idx + 1 < path.Count)
            {
                pathCursor[self.agentId] = idx;
                chosenDir = self.GetDirectionToNeighbor(path[idx + 1]);

                // Fallback: if an intermediate node (e.g., 18 vs 19) differs in scene, jump to next reachable path node
                if (chosenDir == MoveDirection.None)
                {
                    for (int j = idx + 2; j < path.Count; j++)
                    {
                        MoveDirection skipDir = self.GetDirectionToNeighbor(path[j]);
                        if (skipDir != MoveDirection.None)
                        {
                            chosenDir = skipDir;
                            break;
                        }
                    }
                }
            }
        }

        // 2. Last-resort fallback so agent never stalls on an unexpected node
        if (chosenDir == MoveDirection.None)
        {
            chosenDir = ChooseAnyUnvisitedNeighbor(self);
        }

        // 3. Deploy decoy (automatically supports both 1-decoy and 2-decoy match rules)
        bool useDecoy = false;
        if (self.decoysRemaining > 0 && chosenDir != MoveDirection.None)
        {
            if (!triggeredDecoyNodes.TryGetValue(self.agentId, out var fired))
            {
                fired = new HashSet<string>();
                triggeredDecoyNodes[self.agentId] = fired;
            }

            if (!fired.Contains(self.currentNodeId))
            {
                bool matchesPrimary = primaryDecoyNodes.TryGetValue(self.agentId, out string pNode)
                    && self.currentNodeId == pNode;

                bool matchesExtra = initialDecoysByAgent[self.agentId] >= 2
                    && earlyDecoyNodes.TryGetValue(self.agentId, out string eNode)
                    && self.currentNodeId == eNode;

                if (matchesPrimary || matchesExtra)
                {
                    useDecoy = true;
                    fired.Add(self.currentNodeId);
                }
            }
        }

        lastNodeByAgent[self.agentId] = self.currentNodeId;
        return AttackerAction.Move(chosenDir, useDecoy);
    }

    private MoveDirection ChooseAnyUnvisitedNeighbor(AgentSnapshot self)
    {
        lastNodeByAgent.TryGetValue(self.agentId, out string previousNode);

        if (self.canGoUp && self.upNodeId != previousNode) return MoveDirection.Up;
        if (self.canGoRight && self.rightNodeId != previousNode) return MoveDirection.Right;
        if (self.canGoDown && self.downNodeId != previousNode) return MoveDirection.Down;
        if (self.canGoLeft && self.leftNodeId != previousNode) return MoveDirection.Left;

        if (self.canGoUp) return MoveDirection.Up;
        if (self.canGoRight) return MoveDirection.Right;
        if (self.canGoDown) return MoveDirection.Down;
        if (self.canGoLeft) return MoveDirection.Left;

        return MoveDirection.None;
    }
}

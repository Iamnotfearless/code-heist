using System.Collections.Generic;
using UnityEngine;
using HeistSim.Core;

/// <summary>
/// PLAYER-EDITABLE SCRIPT: ATTACKERS STRATEGY
/// ------------------------------------------
/// Give ONLY this file to the Attacking team.
/// Each of the 5 attackers (IDs 0..4) can define:
///   1) A connected node-by-node path toward the Vault using SetPath(id, "Node1", "Node2", ...).
///   2) The node where they launch their 1 decoy using SetDecoyNode(id, "NodeX").
///      While the decoy travels up to 2 nodes ahead, the attacker stays locked until
///      the decoy hits a trap (disarming it) or finishes 2 nodes.
/// </summary>
public class Attackers : MonoBehaviour
{
    private readonly Dictionary<int, List<string>> plannedPaths = new Dictionary<int, List<string>>();
    private readonly Dictionary<int, int> pathCursor = new Dictionary<int, int>();
    private readonly Dictionary<int, string> decoyTriggerNodes = new Dictionary<int, string>();
    private readonly Dictionary<int, string> lastNodeByAgent = new Dictionary<int, string>();

    public void OnMatchStart(MatchContext context)
    {
        plannedPaths.Clear();
        pathCursor.Clear();
        decoyTriggerNodes.Clear();
        lastNodeByAgent.Clear();

        for (int id = 0; id < 5; id++)
        {
            plannedPaths[id] = new List<string>();
            pathCursor[id] = 0;
        }

        // --- EXAMPLE STRATEGY (Edit your 5 attackers' routes & decoy nodes here) ---
        SetPath(0, "1", "2", "3", "4", "7", "32", "31", "28", "33", "34", "35", "36", "37", "43", "42", "39");
        SetPath(1, "1", "2", "3", "8", "9", "13", "14", "16", "17", "18", "19", "20", "21", "25", "26", "28", "33", "34", "35", "36", "37", "38", "39");
        SetPath(2, "1", "2", "3", "8", "9", "10", "11", "13", "14", "16", "17", "18", "19", "20", "21", "22", "23", "22", "21", "25", "26", "28", "33", "34", "35", "36", "37", "43", "42", "39");
        SetPath(3, "1", "2", "3", "4", "7", "32", "24", "25", "21", "20", "24", "30", "29", "28", "33", "40", "41", "42", "39");
        SetPath(4, "1", "2", "3", "8", "9", "13", "11", "10", "9", "8", "7", "32", "31", "28", "33", "34", "35", "36", "37", "43", "42", "39");
        SetDecoyNode(0, "7");
        SetDecoyNode(1, "20");
        SetDecoyNode(2, "28");
        SetDecoyNode(3, "1");
        SetDecoyNode(4, "Node2");
    }

    protected void SetPath(int agentId, params string[] nodeIds)
    {
        plannedPaths[agentId] = new List<string>(nodeIds);
        pathCursor[agentId] = 0;
    }

    protected void SetDecoyNode(int agentId, string nodeId)
    {
        decoyTriggerNodes[agentId] = nodeId;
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
        MoveDirection chosenDir = MoveDirection.None;

        // 1. Follow explicit node-by-node path if configured
        if (plannedPaths.TryGetValue(self.agentId, out var path) && path.Count > 0)
        {
            int idx = path.IndexOf(self.currentNodeId);
            if (idx >= 0 && idx + 1 < path.Count)
            {
                string nextId = path[idx + 1];
                chosenDir = self.GetDirectionToNeighbor(nextId);
            }
        }

        // 3. Check if this attacker should deploy their 1 decoy here
        bool useDecoy = false;
        if (self.decoysRemaining > 0)
        {
            if (decoyTriggerNodes.TryGetValue(self.agentId, out string triggerNode))
            {
                useDecoy = self.currentNodeId == triggerNode;
            }
        }

        lastNodeByAgent[self.agentId] = self.currentNodeId;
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

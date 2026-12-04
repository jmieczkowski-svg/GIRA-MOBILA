using Unity.Netcode;
using UnityEngine;

public class PlayerScore : NetworkBehaviour
{
    private readonly NetworkVariable<int> networkScore = new NetworkVariable<int>(0,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private int offlineScore;

    public int score => IsSpawned ? networkScore.Value : offlineScore;

    public override void OnNetworkSpawn()
    {
        if (IsServer) networkScore.Value = 0;
    }

    public void AddPoints(int points)
    {
        if (points <= 0 || (IsSpawned && !IsServer)) return;
        if (IsSpawned) networkScore.Value += points;
        else offlineScore += points;
    }

    public void ResetScore()
    {
        if (IsSpawned)
        {
            if (IsServer) networkScore.Value = 0;
        }
        else offlineScore = 0;
    }
}

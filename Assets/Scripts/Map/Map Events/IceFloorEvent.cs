using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine.Networking;
using UnityEngine;

public class IceFloorEvent : MapEvent
{
    private bool initialised = false;
    [SerializeField] IceFloor[] iceFloors;
    protected override void StartEvent()
    {
        if (!initialised)
        {
            List<PlayerController> playerControllers = PlayerManager.Instance.GetPlayers();
            foreach (PlayerController playerController in playerControllers)
            {
                playerController.gameObject.AddComponent<IceBreaker>();
            }
            initialised = true;
        }

        foreach (IceFloor iceFloor in iceFloors)
        {
            iceFloor.ActivateIcePice();
        }

        if (TransportSwitcher.Instance && TransportSwitcher.Instance.isUsingRelay && IsServer)
            StartEventClientRpc();
    }

    [ClientRpc]
    void StartEventClientRpc()
    {
        if (IsServer) return; 

        if (!initialised)
        {
            List<PlayerController> playerControllers = PlayerManager.Instance.GetPlayers();
            foreach (PlayerController playerController in playerControllers)
            {
                playerController.gameObject.AddComponent<IceBreaker>();
            }
            initialised = true;
        }

        foreach (IceFloor iceFloor in iceFloors)
        {
            iceFloor.ActivateIcePice();
        }
    }

    protected override void StopEvent()
    {
        foreach (IceFloor  iceFloor in iceFloors)
        {
            iceFloor.ResetFloorPiece();
        }
        IceFloor.ClearSunkenList();
        if (TransportSwitcher.Instance && TransportSwitcher.Instance.isUsingRelay && IsServer)
            StopEventClientRpc();
    }

    [ClientRpc]
    void StopEventClientRpc()
    {
        foreach (IceFloor iceFloor in iceFloors)
        {
            iceFloor.ResetFloorPiece();
        }
        IceFloor.ClearSunkenList();
    }
}

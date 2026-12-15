using System;
using UnityEngine;

namespace CatPanda
{
    // The renderer holds no independent inventory. Positions here are world-space
    // visual bounds centres; the domain remains authoritative when views unload.
    public enum PandaDisplayState { Loose, Carried, Placed }

    public interface IPandaWorldFloor
    {
        int ToyCount { get; }
        int RackCount { get; }
        int ToyType(int id);
        PandaDisplayState ToyState(int id);
        Vector3 DisplayCenter(int id);
        Quaternion DisplayRotation(int id);
        Vector3 RackBase(int rack); // footprint centre, floor height
        Quaternion RackRotation(int rack); // local +Z faces the aisle
        bool IsTallShelf(int rack);
        bool IsIslandBin(int rack);
        int ItemRack(int id);
        float RackScale(int id,int rack);
        int RackType(int rack); // -1 = unbound
        int RackFilled(int rack);
        float RackStockTop(int rack);
        int RackSlots(int rack);
        string DisplayName(int type);
        event Action<int> ToyChanged;
        event Action<int> RackChanged;
    }
}


using UnityEngine;

namespace NordicInteriorsV9
{
    // Records precisely which original pieces this stage supersedes.
    public sealed class NordicHouseInteriorV9 : MonoBehaviour
    {
        public GameObject[] originalPieces;
        public bool[] originalActive;
    }
}

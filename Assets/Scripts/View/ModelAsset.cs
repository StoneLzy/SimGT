using UnityEngine;
namespace SimGT
{
    [System.Serializable]
    public struct Part
    {
        public string name, surface;
        public Vector3 pivot;
        public Mesh mesh;
        // Set only for imported static track parts with no CPU consumers.
        public bool releaseAfterLoad;
    }
    public sealed class ModelAsset : ScriptableObject
    {
        public Part[] parts;
    }
}

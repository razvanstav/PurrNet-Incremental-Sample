using PurrNet;
using UnityEngine;

namespace ProgressiveSample
{
    public interface ISuckable
    {
        NetworkIdentity networkIdentity { get; }
        Rigidbody rigidbody { get; }
        int prefabId { get; }
        ResourceType resourceType { get; }
        double stackAmount { get; }
        int compressionTier { get; }
        float weight { get; }
        void DespawnLoot();
    }
}

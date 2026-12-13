using UnityEngine;

namespace ZombieRoad
{
    // One texture, one GUID: the home portrait is the same artwork installed on the device.
    public sealed class DawnIdentity : ScriptableObject
    {
        public const string Title = "曙光撤离：潮汐线";
        public const string Subtitle = "潮 汐 线";
        public Texture2D portrait;
    }
}

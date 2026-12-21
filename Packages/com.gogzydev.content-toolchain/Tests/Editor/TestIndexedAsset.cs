using System;
using System.Collections.Generic;
using UnityEngine;

namespace ContentToolchain.Tests
{
    /// <summary>A type with every kind of field the index checks care about, to choose keys and values from.</summary>
    internal sealed class TestIndexedAsset : ScriptableObject
    {
        [Serializable]
        public struct Stats
        {
            public int level;
        }

        [Serializable]
        public struct PlainKey
        {
            public int value;
        }

        [ContentKey] public string id;
        [ContentKey] public string otherId;
        public PlainKey plainKey;
        public Stats stats;
        public List<int> numbers;
        public Texture2D texture;
    }
}

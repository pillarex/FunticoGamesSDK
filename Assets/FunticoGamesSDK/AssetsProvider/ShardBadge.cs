using System;
using UnityEngine;

namespace FunticoGamesSDK.AssetsProvider
{
    /// <summary>
    /// The Funtico shard badge. Draw it in a corner of a reward's picture when the reward is shards
    /// (CampaignReward.IsShard), the way funtico.com shows shards, next to the count (Quantity ?? Amount).
    /// </summary>
    public static class ShardBadge
    {
        /// <summary>The badge as a 64x64 PNG, base64-encoded.</summary>
        public const string PngBase64 = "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";

        private static Sprite _sprite;

        /// <summary>The badge as a sprite, created on first use and reused afterwards.</summary>
        public static Sprite Sprite
        {
            get
            {
                if (_sprite == null)
                {
                    var texture = CreateTexture();
                    _sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                    _sprite.name = "FunticoShardBadge";
                }
                return _sprite;
            }
        }

        /// <summary>A new texture of the badge. The caller owns it.</summary>
        public static Texture2D CreateTexture()
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                name = "FunticoShardBadge",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            texture.LoadImage(Convert.FromBase64String(PngBase64));
            return texture;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Fuseblock
{
    public enum PromptKey { None, Use, Interact, Detach, PutDown, Warning }

    public struct Prompt
    {
        public PromptKey key;
        public string text;
        public Sprite icon;
    }

    /// <summary>The short list of things the player can do right now, shown under the crosshair.</summary>
    public class PromptList
    {
        public readonly List<Prompt> rows = new List<Prompt>();
        public void Clear() => rows.Clear();
        public void Add(PromptKey key, string text) => rows.Add(new Prompt { key = key, text = text });
        public void Info(string text, Sprite icon = null) => rows.Add(new Prompt { key = PromptKey.None, text = text, icon = icon });
        public void Warn(string text) => rows.Add(new Prompt { key = PromptKey.Warning, text = text });
    }

    /// <summary>Anything in the world the player can aim at and use, other than fusable parts.</summary>
    public abstract class AimTarget : MonoBehaviour
    {
        /// <summary>Add the prompts this object should show while aimed at.</summary>
        public abstract void Describe(PlayerHands hands, PromptList prompts);
        /// <summary>Left mouse button.</summary>
        public virtual void Use(PlayerHands hands) { }
        /// <summary>The E key.</summary>
        public virtual void Interact(PlayerHands hands) { }
        /// <summary>True if holding the mouse button should keep using it.</summary>
        public virtual bool UseRepeats => false;
        /// <summary>True if it can be used with the mouse while carrying a part.</summary>
        public virtual bool UsableWhileCarrying => false;
    }
}

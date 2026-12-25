using System;
using System.Linq;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace Basis.Hub
{
    /// <summary>
    /// Hält jedes Spiel sofort an, ohne dass es davon weiß: Solange der Stopp gilt, läuft kein Update, LateUpdate, FixedUpdate und
    /// keine Coroutine des Spiels. Das Bild steht und wird weiter gezeichnet. Time.timeScale allein reicht nicht, weil manche Spiele
    /// mit der echten Zeit rechnen und Tasten selbst abfragen.
    /// </summary>
    static class HubStopp
    {
        struct HubTakt { }

        static readonly Type[] Aus = { typeof(Update.ScriptRunBehaviourUpdate), typeof(Update.ScriptRunDelayedDynamicFrameRate), typeof(PreLateUpdate.ScriptRunBehaviourLateUpdate), typeof(FixedUpdate.ScriptRunBehaviourFixedUpdate), typeof(FixedUpdate.ScriptRunDelayedFixedFrameRate) };

        static PlayerLoopSystem vorher;
        static float zeit;
        static bool ton, zeiger;
        static CursorLockMode maus;

        public static bool Steht { get; private set; }

        /// <summary>takt läuft statt des Spiels einmal je Bild.</summary>
        public static void Halte(Action takt)
        {
            if (Steht) return;
            Steht = true;
            vorher = PlayerLoop.GetCurrentPlayerLoop();
            PlayerLoopSystem neu = Ohne(vorher);
            for (int i = 0; i < neu.subSystemList.Length; i++)
            {
                if (neu.subSystemList[i].type != typeof(Update)) continue;
                PlayerLoopSystem u = neu.subSystemList[i];
                u.subSystemList = u.subSystemList.Append(new PlayerLoopSystem { type = typeof(HubTakt), updateDelegate = () => Sicher(takt) }).ToArray();
                neu.subSystemList[i] = u;
            }
            zeit = Time.timeScale;
            ton = AudioListener.pause;
            maus = Cursor.lockState;
            zeiger = Cursor.visible;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            PlayerLoop.SetPlayerLoop(neu);
        }

        public static void Weiter()
        {
            if (!Steht) return;
            Steht = false;
            PlayerLoop.SetPlayerLoop(vorher);
            vorher = default;
            Time.timeScale = zeit;
            AudioListener.pause = ton;
            Cursor.lockState = maus;
            Cursor.visible = zeiger;
        }

        static PlayerLoopSystem Ohne(PlayerLoopSystem s)
        {
            if (s.subSystemList == null) return s;
            s.subSystemList = s.subSystemList.Where(k => !Aus.Contains(k.type)).Select(Ohne).ToArray();
            return s;
        }

        /// <summary>Bliebe hier ein Fehler hängen, stünde das Spiel für immer.</summary>
        static void Sicher(Action takt)
        {
            try { takt(); }
            catch (Exception e) { Debug.LogException(e); Weiter(); }
        }
    }
}

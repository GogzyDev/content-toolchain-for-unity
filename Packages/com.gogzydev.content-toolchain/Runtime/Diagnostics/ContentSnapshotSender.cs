#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System.Text;
using UnityEngine;
using UnityEngine.Networking.PlayerConnection;

namespace ContentToolchain
{
    /// <summary>
    /// Answers the editor's Loaded Content window in a development player: each request gets a snapshot back over the
    /// player connection. Development builds only; release players don't contain it and send nothing.
    /// </summary>
    internal static class ContentSnapshotSender
    {
        private static bool s_Listening;

        /// <summary>Starts answering; called by startup.</summary>
        public static void Listen()
        {
            if (s_Listening)
            {
                return;
            }

            s_Listening = true;
            PlayerConnection.instance.Register(ContentSnapshot.REQUEST_MESSAGE, _ =>
            {
                byte[] json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(ContentSnapshot.Take()));
                PlayerConnection.instance.Send(ContentSnapshot.SNAPSHOT_MESSAGE, json);
            });
        }
    }
}
#endif

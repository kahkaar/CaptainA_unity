using SaySuomi.Diagnostics;
using UnityEngine;

namespace SaySuomi.Storage
{
    /// <summary>
    /// A deletion the server has not confirmed yet. <see cref="ASAUser.Clear"/> keeps it, because
    /// it holds the last copy of the guid and the token.
    /// </summary>
    internal static class PendingDeletion
    {
        private const string GuidKey = "PendingDeleteGuid";
        private const string TokenKey = "PendingDeleteToken";
        private const string RejectionsKey = "PendingDeleteKeyRejected";

        private const int MaxRejections = 2;

        /// <summary>The user to delete, or empty if nothing is pending.</summary>
        public static string Guid => PlayerPrefs.GetString(GuidKey);

        /// <summary>
        /// The user's token. Empty if they had none, or if the app version that started the deletion
        /// did not use tokens.
        /// </summary>
        public static string Token => PlayerPrefs.GetString(TokenKey);

        public static void Save(string guid, string token)
        {
            PlayerPrefs.SetString(GuidKey, guid);
            PlayerPrefs.SetString(TokenKey, token);
            PlayerPrefs.DeleteKey(RejectionsKey);
            PlayerPrefs.Save();
        }

        public static void Clear()
        {
            PlayerPrefs.DeleteKey(GuidKey);
            PlayerPrefs.DeleteKey(TokenKey);
            PlayerPrefs.DeleteKey(RejectionsKey);
            PlayerPrefs.Save();
        }

        /// <summary>Stores a token that was issued after the deletion was requested.</summary>
        public static void SaveToken(string token)
        {
            PlayerPrefs.SetString(TokenKey, token);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Records that the server did not accept the user's token, or would not issue one. The
        /// next launch tries once more with a new token, and then the deletion is dropped.
        /// </summary>
        public static void RecordRejection()
        {
            string guid = Guid;
            int rejections = PlayerPrefs.GetInt(RejectionsKey, 0) + 1;

            if (rejections < MaxRejections)
            {
                PlayerPrefs.SetInt(RejectionsKey, rejections);
                PlayerPrefs.DeleteKey(TokenKey);
                PlayerPrefs.Save();

                Log.Error(
                    "Deletion",
                    "DELETION REJECTED: the server refused the user's token. "
                        + "Retrying once at the next launch."
                );
                Log.Info("Deletion", "Rejected for guid " + guid);
                return;
            }

            Clear();

            Log.Error(
                "Deletion",
                "DELETION ABANDONED: the server refused the user's token twice and STILL HOLDS "
                    + "THIS USER'S DATA."
            );
            Log.Info("Deletion", "A maintainer has to erase this guid by hand: " + guid);
        }
    }
}

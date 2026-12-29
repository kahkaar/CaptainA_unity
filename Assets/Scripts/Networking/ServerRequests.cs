using System.Text;
using SaySuomi.Diagnostics;
using SaySuomi.Storage;
using SaySuomi.Utils;
using UnityEngine;
using UnityEngine.Networking;

namespace SaySuomi.Networking
{
    /// <summary>
    /// Builds every request <see cref="Managers.NetworkManager"/> sends. Recordings are sent as forms, and
    /// everything else as JSON. The URLs come from Secret.cs.
    /// </summary>
    internal static class ServerRequests
    {
        private const string Patch = "PATCH";

        // Both live under /users, so they need no URL of their own in Secret.cs.
        private const string TokenUrl = Secret.DATA_DEL_REQUEST_URL + "/token";

        public static UnityWebRequest CreateUser(BackgroundFormData form)
        {
            // The server also accepts moved_to_finland and finnish_learning_duration, but the app
            // no longer asks for them.
            JsonWriter body = new JsonWriter()
                .BeginObject()
                .String("app_version", ASAUser.AppVersion)
                .String("guid", ASAUser.Guid)
                .String("consent_timestamp", ASAUser.ConsentTimestamp)
                .String("gender", form.Gender)
                .String("age_group", form.AgeGroup)
                .String("native_languages", form.NativeLanguages)
                .String("other_languages", form.OtherLanguages)
                .String("finnish_self_assessment", form.FinnishSelfAssessment)
                .String("background_form_timestamp", ASAUser.BackgroundTimestamp)
                .Int("consent_accepted", ASAUser.ConsentGiven)
                .Int("background_form_completed", 1)
                .EndObject();

            return Json(Secret.ASA_CONSENT_URL, UnityWebRequest.kHttpVerbPOST, body);
        }

        public static UnityWebRequest DeleteUser(string guid, string token)
        {
            return WithToken(
                Json(Secret.DATA_DEL_REQUEST_URL, UnityWebRequest.kHttpVerbDELETE, OnlyGuid(guid)),
                token
            );
        }

        /// <summary>Asks for a token. The server refuses once the user has confirmed one.</summary>
        public static UnityWebRequest IssueToken(string guid)
        {
            return Json(TokenUrl, UnityWebRequest.kHttpVerbPOST, OnlyGuid(guid));
        }

        /// <summary>Tells the server that this device has stored the token.</summary>
        public static UnityWebRequest ConfirmToken(string guid, string token)
        {
            return WithToken(
                Json(TokenUrl + "/confirm", UnityWebRequest.kHttpVerbPOST, OnlyGuid(guid)),
                token
            );
        }

        public static UnityWebRequest FetchProfile()
        {
            JsonWriter body = new JsonWriter()
                .BeginObject()
                .String("guid", ASAUser.Guid)
                .EndObject();

            return Json(Secret.ASA_PROFILE_URL, UnityWebRequest.kHttpVerbPOST, body);
        }

        public static UnityWebRequest SetLevel(string cefrLevel)
        {
            // The level itself rather than a step up or down, so a repeated request is harmless.
            JsonWriter body = new JsonWriter()
                .BeginObject()
                .String("guid", ASAUser.Guid)
                .String("cefr_level", cefrLevel)
                .EndObject();

            return Json(Secret.ASA_SET_LEVEL_URL, Patch, body);
        }

        public static UnityWebRequest SendFeedback(string feedbackType, int rating, string comment)
        {
            JsonWriter body = new JsonWriter()
                .BeginObject()
                .String("guid", ASAUser.Guid)
                .Int("reaction_value", rating)
                .String("feedback_classification", feedbackType);

            // The server answers 422 if this is missing for a recording or sent for anything else.
            if (IsAboutRecording(feedbackType))
            {
                if (ASAUser.AssessmentId == ASAUser.NoAssessment)
                {
                    Log.Error(
                        nameof(ServerRequests),
                        $"Feedback '{feedbackType}' has no assessment to refer to."
                    );
                }

                body.Int("assessment_id", ASAUser.AssessmentId);
            }

            body.String("comment", comment).EndObject();
            return Json(Secret.USER_ASA_FEEDBACK_URL, UnityWebRequest.kHttpVerbPOST, body);
        }

        public static UnityWebRequest AssessSpeech(int taskId, byte[] wav)
        {
            // The server rejects a file name that does not end in .wav.
            WWWForm form = Recording(wav, Const.ASA_FILENAME + ".wav");
            form.AddField("guid", ASAUser.Guid);
            form.AddField("task_id", taskId);

            return Upload(Secret.ASA_URL, form, Const.TIME_OUT_ASA_SECS);
        }

        public static UnityWebRequest ScorePronunciation(string transcript, byte[] wav)
        {
            WWWForm form = Recording(wav, Const.FILE_NAME_POST);
            form.AddField("transcript", transcript);
            form.AddField("model_code", "1");

            // This URL may be plain HTTP, reportedly for speed.
            return Upload(Secret.AUDIO_URL, form, Const.TIME_OUT_SECS);
        }

        /// <param name="number">One number, or several separated by commas.</param>
        public static UnityWebRequest ScoreNumber(string number, byte[] wav)
        {
            WWWForm form = Recording(wav, Const.FILE_NAME_POST);
            form.AddField("target_number", number);

            return Upload(Secret.NUMBER_AUDIO_URL, form, Const.TIME_OUT_SECS);
        }

        private static bool IsAboutRecording(string feedbackType)
        {
            return feedbackType is "self_assessment" or "result_accuracy" or "result_understanding";
        }

        private static JsonWriter OnlyGuid(string guid)
        {
            return new JsonWriter().BeginObject().String("guid", guid).EndObject();
        }

        private static UnityWebRequest WithToken(UnityWebRequest request, string token)
        {
            request.SetRequestHeader("Authorization", "Bearer " + token);
            return request;
        }

        private static WWWForm Recording(byte[] wav, string fileName)
        {
            WWWForm form = new WWWForm();
            form.AddBinaryData("file", wav, fileName, "audio/wav");
            return form;
        }

        private static UnityWebRequest Upload(string url, WWWForm form, int timeoutSeconds)
        {
            UnityWebRequest request = UnityWebRequest.Post(url, form);
            request.timeout = timeoutSeconds;
            return request;
        }

        private static UnityWebRequest Json(string url, string method, JsonWriter body)
        {
            return new UnityWebRequest(url, method)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body.ToString()))
                {
                    contentType = "application/json",
                },
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = Const.TIME_OUT_SECS,
            };
        }
    }
}

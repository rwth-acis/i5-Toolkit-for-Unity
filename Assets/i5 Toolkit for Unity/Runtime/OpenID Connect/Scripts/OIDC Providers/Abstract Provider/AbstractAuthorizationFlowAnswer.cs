using System;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Data description of the answer that is received after the access token was requested in the
    /// authorization flow
    /// </summary>
    [Serializable]
    public class AbstractAuthorizationFlowAnswer
    {
        /// <summary>
        /// The access token that authorizes access to protected resources
        /// </summary>
        public string access_token;
        /// <summary>
        /// The type of the access token, usually "Bearer"
        /// </summary>
        public string token_type;
        /// <summary>
        /// The scopes that were granted, separated by spaces
        /// </summary>
        public string scope;
        /// <summary>
        /// The lifetime of the access token in seconds, 0 if the provider did not send it
        /// </summary>
        public int expires_in;
        /// <summary>
        /// The refresh token that can be used to request a new access token, empty if the provider did not send it
        /// </summary>
        public string refresh_token;
        /// <summary>
        /// The ID token (a JSON Web Token) that contains information about the authenticated user,
        /// empty if the provider did not send it
        /// </summary>
        public string id_token;
        /// <summary>
        /// The error code if the token request failed, empty otherwise
        /// </summary>
        public string error;
        /// <summary>
        /// A human-readable description of the error, empty if there was none
        /// </summary>
        public string error_description;
    }
}

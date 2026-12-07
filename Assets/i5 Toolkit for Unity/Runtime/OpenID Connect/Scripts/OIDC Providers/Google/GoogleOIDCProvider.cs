using i5.Toolkit.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using System.Security.Cryptography;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Implementation of the OpenID Connect Learning Layers Provider
    /// More information can be found here: https://auth.las2peer.org/auth/
    /// </summary>
    public class GoogleOidcProvider : AbstractOidcProvider
    {
        /// <summary>
        /// The generated valid session token
        /// </summary>
        private string state;

        /// <summary>
        /// Creates a new instance of the Learning Layers client
        /// </summary>
        public GoogleOidcProvider() : base()
        {
            serverName = "https://accounts.google.com";
        }

        /// <summary>
        /// Creates a sequence of 30 random numbers which is used as the session token
        /// </summary>
        public void GenerateCSRFToken()
        {
#if (UNITY_STANDALONE_WIN || UNITY_EDITOR)
            RandomNumberGenerator rng = RandomNumberGenerator.Create();
            byte[] randomNumber = new byte[30];
            rng.GetBytes(randomNumber);
            string token = "";
            for(int i=0;i<30;i++)
            {
                token += (randomNumber[i] % 10).ToString();
            }
            state = token;

#else
            string token = "";
            for(int i=0;i<30;i++)
            {
                token += (UnityEngine.Random.Range(0f, 9f)).ToString();
            }
            state = token;
#endif
        }

        /// <summary>
        /// Parses the answer of the token endpoint as a Google answer
        /// </summary>
        /// <param name="json">The JSON content of the answer</param>
        /// <returns>Returns the parsed answer or null if the content could not be parsed</returns>
        protected override AbstractAuthorizationFlowAnswer ParseTokenResponse(string json)
        {
            return JsonSerializer.FromJson<GoogleAuthorizationFlowAnswer>(json);
        }

        /// <summary>
        /// Parses the answer of the user info endpoint as a Google user info
        /// </summary>
        /// <param name="json">The JSON content of the answer</param>
        /// <returns>Returns the parsed user info or null if the content could not be parsed</returns>
        protected override IUserInfo ParseUserInfo(string json)
        {
            return JsonSerializer.FromJson<GoogleUserInfo>(json);
        }

        /// <summary>
        /// Extracts the authorization code from parameters of a Web answer
        /// </summary>
        /// <param name="redirectParameters">Parameters of a Web answer as a dictionary</param>
        /// <returns>The authorization code if it could be found, otherwise an empty string is returned</returns>
        public override string GetAuthorizationCode(Dictionary<string, string> redirectParameters)
        {
            if (redirectParameters.ContainsKey("state") && redirectParameters["state"].Equals(state))
            {
                if (redirectParameters.ContainsKey("code"))
                {
                    return redirectParameters["code"];
                }
                else
                {
                    i5Debug.LogError("Redirect parameters did not contain authorization code", this);
                    return "";
                }
            }
            else
            {
                i5Debug.LogError("Invalid state parameter", this);
                return "";
            }
        }

        /// <summary>
        /// Opens the login page in the system's default Web browser, sets the required endpoints
        /// </summary>
        /// <param name="scopes">The OpenID Connect scopes that the user must agree to</param>
        /// <param name="redirectUri">The URI to which the browser should redirect after the successful login</param>
        public override void OpenLoginPage(string[] scopes, string redirectUri)
        {
            GenerateCSRFToken();
            string responseType = AuthorizationFlow == AuthorizationFlow.AUTHORIZATION_CODE ? "code" : "token";
            string uriScopes = UriUtils.WordArrayToSpaceEscapedString(scopes);
            string uri = authorizationEndpoint + $"?client_id={ClientData.ClientId}" + $"&response_type={responseType}" +
                    $"&redirect_uri={redirectUri}" + $"&scope={uriScopes}" + $"&state={state}";
            Browser.OpenURL(uri);
        }
    }
}

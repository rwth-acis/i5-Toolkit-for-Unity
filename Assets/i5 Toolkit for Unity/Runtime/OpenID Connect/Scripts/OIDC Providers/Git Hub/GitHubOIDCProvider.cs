using i5.Toolkit.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Implementation of the OpenID Connect GitHub Provider
    /// </summary>
    public class GitHubOidcProvider : AbstractOidcProvider
    {
        /// <summary>
        /// Creates a new instance of the GitHub client
        /// </summary>
        public GitHubOidcProvider() : base()
        {
            serverName = "https://github.com/";
            authorizationEndpoint = "https://github.com/login/oauth/authorize";
            tokenEndpoint = "https://github.com/login/oauth/access_token";
            userInfoEndpoint = "https://api.github.com/user";
            RestConnector = new JsonEncodeUnityWebRequestRestConnector();
        }


        /// <summary>
        /// Creates the HTTP headers for a request to the token endpoint
        /// GitHub additionally needs the Accept header so that the answer is sent as JSON
        /// </summary>
        /// <returns>Returns the headers as a dictionary</returns>
        protected override Dictionary<string, string> CreateTokenRequestHeaders()
        {
            Dictionary<string, string> headers = base.CreateTokenRequestHeaders();
            headers["Accept"] = "application/json";
            return headers;
        }

        /// <summary>
        /// Parses the answer of the token endpoint as a GitHub answer
        /// </summary>
        /// <param name="json">The JSON content of the answer</param>
        /// <returns>Returns the parsed answer or null if the content could not be parsed</returns>
        protected override AbstractAuthorizationFlowAnswer ParseTokenResponse(string json)
        {
            return JsonSerializer.FromJson<GitHubAuthorizationFlowAnswer>(json);
        }

        /// <summary>
        /// Creates the HTTP headers for a request to the user info endpoint
        /// GitHub expects the access token with the "token" scheme
        /// </summary>
        /// <param name="accessToken">The access token to authenticate the user</param>
        /// <returns>Returns the headers as a dictionary</returns>
        protected override Dictionary<string, string> CreateUserInfoRequestHeaders(string accessToken)
        {
            return new Dictionary<string, string>()
            {
                { "Authorization", $"token {accessToken}" }
            };
        }

        /// <summary>
        /// Parses the answer of the user info endpoint as GitHub user info
        /// </summary>
        /// <param name="json">The JSON content of the answer</param>
        /// <returns>Returns the parsed user info or null if the content could not be parsed</returns>
        protected override IUserInfo ParseUserInfo(string json)
        {
            return JsonSerializer.FromJson<GitHubUserInfo>(json);
        }

        /// <summary>
        /// Opens the GitHUb login page in the system's default Web browser
        /// </summary>
        /// <param name="scopes">The OpenID Connect scopes that the user must agree to</param>
        /// <param name="redirectUri">The URI to which the browser should redirect after the successful login</param>
        public override void OpenLoginPage(string[] scopes, string redirectUri)
        {
            if (ClientData == null)
            {
                i5Debug.LogError("No client data supplied for the OpenID Connect Client.\n" +
                    "Initialize this provider with an OpenID Connect Data file.", this);
                return;
            }

            string responseType = AuthorizationFlow == AuthorizationFlow.AUTHORIZATION_CODE ? "code" : "token";
            string uriScopes = UriUtils.WordArrayToSpaceEscapedString(scopes);
            string uri = authorizationEndpoint + $"?client_id={ClientData.ClientId}&redirect_uri={redirectUri}" + $"&response_type={responseType}&scope={uriScopes}";
            Browser.OpenURL(uri);
        }
    } 
}
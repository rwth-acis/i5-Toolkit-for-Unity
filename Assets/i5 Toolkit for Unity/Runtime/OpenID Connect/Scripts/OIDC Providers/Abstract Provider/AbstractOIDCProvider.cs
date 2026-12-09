using i5.Toolkit.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Implementation of the Abstract OpenID Connect Provider
    /// </summary>
    public abstract class AbstractOidcProvider : IOidcProvider
    {
        /// <summary>
        /// The OIDC server url - Used for accessing the endpoints published at its well-known URL
        /// </summary>
        protected string serverName;
        /// <summary>
        /// The endpoint for the log in
        /// </summary>
        protected string authorizationEndpoint;
        /// <summary>
        /// The end point where the access token can be requested
        /// </summary>
        protected string tokenEndpoint;
        /// <summary>
        /// The end point where user information can be requested
        /// </summary>
        protected string userInfoEndpoint;

        /// <summary>
        /// Gets or sets the used authorization flow
        /// </summary>
        public AuthorizationFlow AuthorizationFlow { get; set; }

        /// <summary>
        /// Specifies how the REST API of the Web service is accessed
        /// </summary>
        public IRestConnector RestConnector { get; set; }

        /// <summary>
        /// Client data that are required to authorize the client at the provider
        /// </summary>
        public ClientData ClientData { get; set; }

        /// <summary>
        /// Serializer that is responsible for parsing JSON data and converting to JSON
        /// </summary>
        public IJsonSerializer JsonSerializer { get; set; }

        /// <summary>
        /// The implementation that should accesss the browser
        /// </summary>
        public IBrowser Browser { get; set; }

        /// <summary>
        /// Creates a new instance of the client
        /// </summary>
        protected AbstractOidcProvider()
        {
            RestConnector = new UnityWebRequestRestConnector();
            JsonSerializer = new JsonUtilityAdapter();
            Browser = new Browser();
        }

        public string ServerName()
        {
            return serverName;
        }

        protected virtual bool CheckEndpoints(bool printError = true)
        {
            if (string.IsNullOrEmpty(authorizationEndpoint)
                && string.IsNullOrEmpty(userInfoEndpoint)
                && string.IsNullOrEmpty(tokenEndpoint))
            {
                if (printError)
                {
                    i5Debug.LogError("Endpoints are not set up. Call FetchEndpointsAsync first or set them up manually.", this);
                }
                return false;
            }
            else
            {
                bool allCorrect = true;
                if (string.IsNullOrEmpty(authorizationEndpoint))
                {
                    if (printError)
                    {
                        i5Debug.LogError("Authorization endpoint is not set. Call FetchEndpointsAsync first or set it manually.", this);
                    }
                    allCorrect = false;
                }
                if (string.IsNullOrEmpty(userInfoEndpoint))
                {
                    if (printError)
                    {
                        i5Debug.LogError("User info endpoint is not set. Call FetchEndpointsAsync first or set it manually.", this);
                    }
                    allCorrect = false;
                }
                if (string.IsNullOrEmpty(tokenEndpoint))
                {
                    if (printError)
                    {
                        i5Debug.LogError("Token endpoint is not set. Call FetchEndpointsAsync first or set it manually.", this);
                    }
                    allCorrect = false;
                }
                return allCorrect;
            }
        }

        /// <summary>
        /// Sets the required endpoints
        /// </summary>
        public async virtual Task<EndpointsData> InitializeEndpointsAsync()
        {

            if (!CheckEndpoints(false))
            {
                EndpointsData endpoints = await RequestEndpointsDataAsync();
                authorizationEndpoint = endpoints.authorization_endpoint;
                tokenEndpoint = endpoints.token_endpoint;
                userInfoEndpoint = endpoints.userinfo_endpoint;
                return endpoints;
            }
            else
            {
                return new EndpointsData(authorizationEndpoint, tokenEndpoint, userInfoEndpoint);
            }
        }

        /// <summary>
        /// Extracts the required endpoints from the well-known definition of the server
        /// </summary>
        protected async Task<EndpointsData> RequestEndpointsDataAsync()
        {
            Debug.Log("Fetching endpoints.");
            WebResponse<string> response = await RestConnector.GetAsync(serverName + "/.well-known/openid-configuration");
            if (response.Successful)
            {
                EndpointsData endpoints = JsonSerializer.FromJson<EndpointsData>(response.Content);
                return endpoints;
            }
            else
            {
                i5Debug.LogError("Endpoints could not be fetched. Check the provided server.", this);
                return new EndpointsData("", "", "");
            }
        }

        /// <summary>
        /// Gets the access token based on a previously retrieved authorization code
        /// </summary>
        /// <param name="code">The authorization code</param>
        /// <param name="redirectUri">The redirect URI which was used during the login</param>
        /// <returns>Returns the access token if it could be retrieved; otherwise it returns an empty string</returns>
        /// <remarks>Obsolete: use or override <see cref="RequestTokensAsync(string, string)"/> instead.
        /// This method will be removed in a future major version.</remarks>
        [Obsolete("Use RequestTokensAsync instead and read the access token from the Answer of its result. This method will be removed in a future major version.")]
        public virtual async Task<string> GetAccessTokenFromCodeAsync(string code, string redirectUri)
        {
            TokenRequestResult result = await RequestTokensAsync(code, redirectUri);
            return result != null && result.Success ? result.Answer.access_token : "";
        }

        /// <summary>
        /// Requests the tokens (the complete answer of the token endpoint) based on a previously retrieved authorization code
        /// </summary>
        /// <param name="code">The authorization code</param>
        /// <param name="redirectUri">The redirect URI which was used during the login</param>
        /// <returns>Returns a result that contains the authorization answer if the request was successful and
        /// the answer contains an access token; otherwise it describes why the request failed
        /// (the reason is also logged as an error)</returns>
        public virtual Task<TokenRequestResult> RequestTokensAsync(string code, string redirectUri)
        {
            return SendTokenRequestAsync(new Dictionary<string, string>()
            {
                { "grant_type", "authorization_code" },
                { "redirect_uri", redirectUri },
                { "code", code }
            });
        }

        /// <summary>
        /// Sends a request to the token endpoint with the client credentials and the given form fields
        /// and parses the answer. This is the only place that posts to the token endpoint.
        /// </summary>
        /// <param name="fields">The form fields of the request, e.g. the grant type and the authorization code</param>
        /// <returns>Returns a result that contains the parsed answer if the request was successful and
        /// the answer contains an access token; otherwise it describes why the request failed
        /// (the reason is also logged as an error)</returns>
        protected virtual async Task<TokenRequestResult> SendTokenRequestAsync(Dictionary<string, string> fields)
        {
            if (ClientData == null)
            {
                string message = "No client data supplied for the OpenID Connect Client.\n" +
                    "Initialize this provider with an OpenID Connect Data file.";
                i5Debug.LogError(message, this);
                return TokenRequestResult.Failed(TokenRequestErrorKind.MissingClientData, message);
            }

            if (string.IsNullOrEmpty(tokenEndpoint))
            {
                await InitializeEndpointsAsync();
            }

            WWWForm form = new WWWForm();
            form.AddField("client_id", ClientData.ClientId);
            form.AddField("client_secret", ClientData.ClientSecret);
            foreach (KeyValuePair<string, string> field in fields)
            {
                form.AddField(field.Key, field.Value);
            }

            WebResponse<string> response = await RestConnector.PostAsync(tokenEndpoint, form.data, CreateTokenRequestHeaders());
            if (!response.Successful)
            {
                i5Debug.LogError(response.ErrorMessage + ": " + response.Content, this);
                if (response.Code == 0)
                {
                    return TokenRequestResult.Failed(TokenRequestErrorKind.NetworkError, response.ErrorMessage);
                }

                // the provider might have explained the error in the body (e.g. invalid_grant)
                AbstractAuthorizationFlowAnswer errorAnswer = TryParseTokenResponse(response.Content);
                if (errorAnswer != null && !string.IsNullOrEmpty(errorAnswer.error))
                {
                    return TokenRequestResult.Failed(TokenRequestErrorKind.ProviderError,
                        "The token endpoint returned an error: " + errorAnswer.error + " " + errorAnswer.error_description,
                        response.Code, errorAnswer.error, errorAnswer.error_description);
                }
                return TokenRequestResult.Failed(TokenRequestErrorKind.HttpError,
                    response.ErrorMessage + ": " + response.Content, response.Code);
            }

            AbstractAuthorizationFlowAnswer answer = TryParseTokenResponse(response.Content);
            if (answer == null)
            {
                i5Debug.LogError("Could not parse the token response", this);
                return TokenRequestResult.Failed(TokenRequestErrorKind.InvalidResponse,
                    "Could not parse the token response", response.Code);
            }
            if (!string.IsNullOrEmpty(answer.error))
            {
                i5Debug.LogError("The token endpoint returned an error: " + answer.error + " " + answer.error_description, this);
                return TokenRequestResult.Failed(TokenRequestErrorKind.ProviderError,
                    "The token endpoint returned an error: " + answer.error + " " + answer.error_description,
                    response.Code, answer.error, answer.error_description);
            }
            if (string.IsNullOrEmpty(answer.access_token))
            {
                i5Debug.LogError("The token response did not contain an access token", this);
                return TokenRequestResult.Failed(TokenRequestErrorKind.MissingAccessToken,
                    "The token response did not contain an access token", response.Code);
            }
            return TokenRequestResult.Succeeded(answer);
        }

        /// <summary>
        /// Parses a token response without throwing
        /// </summary>
        /// <param name="json">The content of the answer</param>
        /// <returns>Returns the parsed answer or null if the content could not be parsed</returns>
        private AbstractAuthorizationFlowAnswer TryParseTokenResponse(string json)
        {
            try
            {
                return ParseTokenResponse(json);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Creates the HTTP headers for a request to the token endpoint
        /// </summary>
        /// <returns>Returns the headers as a dictionary</returns>
        protected virtual Dictionary<string, string> CreateTokenRequestHeaders()
        {
            return new Dictionary<string, string>()
            {
                { "Content-Type", "application/x-www-form-urlencoded" }
            };
        }

        /// <summary>
        /// Parses the content of an answer of the token endpoint
        /// </summary>
        /// <param name="json">The JSON content of the answer</param>
        /// <returns>Returns the parsed answer or null if the content could not be parsed</returns>
        protected virtual AbstractAuthorizationFlowAnswer ParseTokenResponse(string json)
        {
            return JsonSerializer.FromJson<AbstractAuthorizationFlowAnswer>(json);
        }

        /// <summary>
        /// Creates the HTTP headers for a request to the user info endpoint
        /// </summary>
        /// <param name="accessToken">The access token to authenticate the user</param>
        /// <returns>Returns the headers as a dictionary</returns>
        protected virtual Dictionary<string, string> CreateUserInfoRequestHeaders(string accessToken)
        {
            return new Dictionary<string, string>()
            {
                { "Authorization", $"Bearer {accessToken}" }
            };
        }

        /// <summary>
        /// Parses the content of an answer of the user info endpoint
        /// </summary>
        /// <param name="json">The JSON content of the answer</param>
        /// <returns>Returns the parsed user info or null if the content could not be parsed</returns>
        protected virtual IUserInfo ParseUserInfo(string json)
        {
            return JsonSerializer.FromJson<AbstractUserInfo>(json);
        }

        /// <summary>
        /// Gets the access token from a list of parameters in a Web answer
        /// </summary>
        /// <param name="redirectParameters">The parameters of the Web answer as a dictionary</param>
        /// <returns>Returns the access token if it exists in the parameters,
        /// otherwise an empty string is returned</returns>
        public virtual string GetAccessToken(Dictionary<string, string> redirectParameters)
        {
            if (redirectParameters.ContainsKey("token"))
            {
                return redirectParameters["token"];
            }
            else
            {
                i5Debug.LogError("Redirect parameters did not contain access token", this);
                return "";
            }
        }

        /// <summary>
        /// Gets information about the logged in user from the provider
        /// </summary>
        /// <param name="accessToken">The access token to authenticate the user</param>
        /// <returns>Returns information about the logged in user if the request was successful, otherwise null</returns>
        public virtual async Task<IUserInfo> GetUserInfoAsync(string accessToken)
        {
            WebResponse<string> webResponse = await RestConnector.GetAsync(userInfoEndpoint, CreateUserInfoRequestHeaders(accessToken));
            if (webResponse.Successful)
            {
                IUserInfo userInfo = ParseUserInfo(webResponse.Content);
                if (userInfo == null)
                {
                    i5Debug.LogError("Could not parse user info", this);
                }
                return userInfo;
            }
            else
            {
                i5Debug.LogError($"Error fetching the user info: {webResponse.ErrorMessage}\n{webResponse.Content}", this);
                return default;
            }
        }

        /// <summary>
        /// Gets information about the logged in user from the idtoken
        /// </summary>
        /// <param name="idToken">The id token to received from authentication</param>
        /// <returns>Returns information about the logged in user</returns>
        public virtual IUserInfo GetUserInfo<T>(string idToken) where T : AbstractUserInfo
        {
            T userInfo = DecodeIDToken<T>(idToken);
            if (userInfo == null)
            {
                i5Debug.LogError("Could not parse user info", this);
            }
            return userInfo;
        }

        /// <summary>
        /// Checks if the access token is valid by checking it at the provider
        /// </summary>
        /// <param name="accessToken">The access token that should be checked</param>
        /// <returns>True if the access token is valid, otherwise false</returns>
        public virtual async Task<bool> CheckAccessTokenAsync(string accessToken)
        {
            IUserInfo userInfo = await GetUserInfoAsync(accessToken);
            return userInfo != null;
        }

        /// <summary>
        /// Opens the login page in the system's default Web browser
        /// </summary>
        /// <param name="scopes">The OpenID Connect scopes that the user must agree to</param>
        /// <param name="redirectUri">The URI to which the browser should redirect after the successful login</param>
        public virtual void OpenLoginPage(string[] scopes, string redirectUri)
        {
            if (ClientData == null)
            {
                i5Debug.LogError("No client data supplied for the OpenID Connect Client.\n" +
                    "Initialize this provider with an OpenID Connect Data file.", this);
                return;
            }

            if (!CheckEndpoints())
            {
                i5Debug.LogError("Aborted opening login page since the endpoints are not set up.", this);
                return;
            }

            string responseType = AuthorizationFlow == AuthorizationFlow.AUTHORIZATION_CODE ? "code" : "token";
            string uriScopes = UriUtils.WordArrayToSpaceEscapedString(scopes);
            string uri = authorizationEndpoint + $"?response_type={responseType}&scope={uriScopes}" +
                $"&client_id={ClientData.ClientId}&redirect_uri={redirectUri}";
            Browser.OpenURL(uri);
        }

        /// <summary>
        /// Extracts the authorization code from parameters of a Web answer
        /// </summary>
        /// <param name="redirectParameters">Parameters of a Web answer as a dictionary</param>
        /// <returns>The authorization code if it could be found, otherwise an empty string is returned</returns>
        public virtual string GetAuthorizationCode(Dictionary<string, string> redirectParameters)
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

        /// <summary>
        /// Checks if the provider included error messages in the parameters of a Web answer
        /// </summary>
        /// <param name="parameters">The parameters of a Web answer as a dictionary</param>
        /// <param name="errorMessage">The error message that the provider included, empty if no error exists</param>
        /// <returns>Returns true if the parameters contain an error message, otherwise false</returns>
        public virtual bool ParametersContainError(Dictionary<string, string> parameters, out string errorMessage)
        {
            if (parameters.ContainsKey("error"))
            {
                errorMessage = parameters["error"];
                return true;
            }
            errorMessage = "";
            return false;
        }

        /// <summary>
        /// Decodes a JWT using Base64 to get user info
        /// </summary>
        /// <param name="idtoken">The id token returned in the AuthorizationFlowAnswer</param>
        /// <returns>The user info from the id token</returns>
        public virtual T DecodeIDToken<T>(string idtoken) where T : AbstractUserInfo
        {
            byte[] data = Convert.FromBase64String(idtoken);
            string decodedToken = System.Text.Encoding.UTF8.GetString(data);
            T userInfo = JsonSerializer.FromJson<T>(decodedToken);
            return userInfo;
        }
    }
}
using System;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// The tokens that an OpenID Connect provider issued for a login.
    /// The object is immutable: a new instance is created whenever the tokens change.
    /// </summary>
    public class OidcTokens
    {
        /// <summary>
        /// The access token that authorizes access to protected resources
        /// </summary>
        public string AccessToken { get; }

        /// <summary>
        /// The type of the access token, usually "Bearer"; null if the provider did not send it
        /// </summary>
        public string TokenType { get; }

        /// <summary>
        /// The ID token (a JSON Web Token) with information about the authenticated user;
        /// null if the provider did not send it
        /// </summary>
        public string IdToken { get; }

        /// <summary>
        /// The refresh token which can be used to request a new access token;
        /// null if the provider did not send it
        /// </summary>
        public string RefreshToken { get; }

        /// <summary>
        /// The scopes that the provider granted; empty if the provider did not send them
        /// </summary>
        public string[] Scopes { get; }

        /// <summary>
        /// The point in time (UTC) at which the access token expires;
        /// null if the provider did not send a (positive) lifetime
        /// </summary>
        public DateTime? ExpiresAt { get; }

        /// <summary>
        /// Creates a new token set
        /// </summary>
        /// <param name="accessToken">The access token; must not be empty</param>
        /// <param name="tokenType">The type of the access token</param>
        /// <param name="idToken">The ID token</param>
        /// <param name="refreshToken">The refresh token</param>
        /// <param name="scopes">The granted scopes</param>
        /// <param name="expiresAt">The point in time (UTC) at which the access token expires</param>
        /// <exception cref="ArgumentException">Thrown if the access token is null or empty</exception>
        public OidcTokens(string accessToken, string tokenType = null, string idToken = null,
            string refreshToken = null, string[] scopes = null, DateTime? expiresAt = null)
        {
            if (string.IsNullOrEmpty(accessToken))
            {
                throw new ArgumentException("The access token must not be empty.", nameof(accessToken));
            }

            AccessToken = accessToken;
            TokenType = NullIfEmpty(tokenType);
            IdToken = NullIfEmpty(idToken);
            RefreshToken = NullIfEmpty(refreshToken);
            Scopes = scopes ?? Array.Empty<string>();
            ExpiresAt = expiresAt;
        }

        /// <summary>
        /// Creates a token set from the answer of a token endpoint
        /// </summary>
        /// <param name="answer">The answer of the token endpoint</param>
        /// <param name="receivedAtUtc">The point in time (UTC) at which the answer was received;
        /// the relative lifetime of the answer is added to it to get the absolute expiry time</param>
        /// <returns>Returns the token set</returns>
        /// <exception cref="ArgumentNullException">Thrown if the answer is null</exception>
        /// <exception cref="ArgumentException">Thrown if the answer does not contain an access token</exception>
        public static OidcTokens FromAuthorizationAnswer(AbstractAuthorizationFlowAnswer answer, DateTime receivedAtUtc)
        {
            if (answer == null)
            {
                throw new ArgumentNullException(nameof(answer));
            }

            string[] scopes = string.IsNullOrEmpty(answer.scope)
                ? null
                : answer.scope.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            DateTime? expiresAt = answer.expires_in > 0 ? receivedAtUtc.AddSeconds(answer.expires_in) : (DateTime?)null;

            return new OidcTokens(answer.access_token, answer.token_type, answer.id_token,
                answer.refresh_token, scopes, expiresAt);
        }

        private static string NullIfEmpty(string value)
        {
            return string.IsNullOrEmpty(value) ? null : value;
        }
    }
}

using System;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Result of a request to the token endpoint of an OpenID Connect provider.
    /// Contains the answer if the request was successful; otherwise it describes why the request failed.
    /// </summary>
    public class TokenRequestResult
    {
        /// <summary>
        /// True if the request was successful and the answer contains an access token
        /// </summary>
        public bool Success { get; }

        /// <summary>
        /// The answer of the token endpoint; only set if the request was successful
        /// </summary>
        public AbstractAuthorizationFlowAnswer Answer { get; }

        /// <summary>
        /// Why the request failed; <see cref="TokenRequestErrorKind.None"/> if it was successful
        /// </summary>
        public TokenRequestErrorKind ErrorKind { get; }

        /// <summary>
        /// The HTTP status code of the response; 0 if no response was received (e.g. a network error)
        /// </summary>
        public long StatusCode { get; }

        /// <summary>
        /// The OAuth error code of the provider, e.g. invalid_grant; null if the provider did not send one
        /// </summary>
        public string Error { get; }

        /// <summary>
        /// The OAuth error description of the provider; null if the provider did not send one
        /// </summary>
        public string ErrorDescription { get; }

        /// <summary>
        /// Human-readable summary of the result; does not contain secrets or tokens
        /// </summary>
        public string Message { get; }

        private TokenRequestResult(bool success, AbstractAuthorizationFlowAnswer answer, TokenRequestErrorKind errorKind,
            string message, long statusCode, string error, string errorDescription)
        {
            Success = success;
            Answer = answer;
            ErrorKind = errorKind;
            Message = message;
            StatusCode = statusCode;
            Error = error;
            ErrorDescription = errorDescription;
        }

        /// <summary>
        /// Creates a result for a successful request
        /// </summary>
        /// <param name="answer">The answer of the token endpoint; must not be null</param>
        /// <returns>Returns the successful result</returns>
        /// <exception cref="ArgumentNullException">Thrown if the answer is null</exception>
        public static TokenRequestResult Succeeded(AbstractAuthorizationFlowAnswer answer)
        {
            if (answer == null)
            {
                throw new ArgumentNullException(nameof(answer));
            }
            return new TokenRequestResult(true, answer, TokenRequestErrorKind.None, "The token request was successful.", 0, null, null);
        }

        /// <summary>
        /// Creates a result for a failed request
        /// </summary>
        /// <param name="kind">Why the request failed</param>
        /// <param name="message">Human-readable summary; must not contain secrets or tokens</param>
        /// <param name="statusCode">The HTTP status code; 0 if no response was received</param>
        /// <param name="error">The OAuth error code, if the provider sent one</param>
        /// <param name="errorDescription">The OAuth error description, if the provider sent one</param>
        /// <returns>Returns the failed result</returns>
        public static TokenRequestResult Failed(TokenRequestErrorKind kind, string message,
            long statusCode = 0, string error = null, string errorDescription = null)
        {
            return new TokenRequestResult(false, null, kind, message, statusCode, error, errorDescription);
        }

        /// <summary>
        /// Returns the human-readable summary of the result
        /// </summary>
        /// <returns>Returns <see cref="Message"/></returns>
        public override string ToString()
        {
            return Message;
        }
    }
}

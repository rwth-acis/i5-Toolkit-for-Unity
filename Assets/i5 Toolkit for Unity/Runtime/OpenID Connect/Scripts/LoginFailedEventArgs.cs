using System;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Event arguments that describe why a login attempt failed
    /// </summary>
    public class LoginFailedEventArgs : EventArgs
    {
        /// <summary>
        /// The reason why the login failed
        /// </summary>
        public LoginFailureReason Reason { get; }

        /// <summary>
        /// Human-readable description of the failure
        /// </summary>
        public string Message { get; }

        /// <summary>
        /// The error code that the provider sent in the redirect, e.g. access_denied;
        /// only set if the reason is <see cref="LoginFailureReason.ProviderError"/>
        /// </summary>
        public string ProviderError { get; }

        /// <summary>
        /// The error description that the provider sent in the redirect, if it sent one
        /// </summary>
        public string ProviderErrorDescription { get; }

        /// <summary>
        /// The failed result of the token request;
        /// only set if the reason is <see cref="LoginFailureReason.TokenRequestFailed"/> and the provider returned a result
        /// </summary>
        public TokenRequestResult TokenRequest { get; }

        /// <summary>
        /// The exception that caused the failure, if there was one
        /// </summary>
        public Exception Exception { get; }

        /// <summary>
        /// Creates new event arguments for a failed login
        /// </summary>
        /// <param name="reason">The reason why the login failed</param>
        /// <param name="message">Human-readable description of the failure</param>
        /// <param name="providerError">The error code that the provider sent in the redirect</param>
        /// <param name="providerErrorDescription">The error description that the provider sent in the redirect</param>
        /// <param name="tokenRequest">The failed result of the token request</param>
        /// <param name="exception">The exception that caused the failure</param>
        public LoginFailedEventArgs(LoginFailureReason reason, string message, string providerError = null,
            string providerErrorDescription = null, TokenRequestResult tokenRequest = null, Exception exception = null)
        {
            Reason = reason;
            Message = message;
            ProviderError = providerError;
            ProviderErrorDescription = providerErrorDescription;
            TokenRequest = tokenRequest;
            Exception = exception;
        }
    }
}

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// The reason why a login attempt failed
    /// </summary>
    public enum LoginFailureReason
    {
        /// <summary>
        /// The OIDC provider or the redirect receiver is not set
        /// </summary>
        ConfigurationError,
        /// <summary>
        /// The endpoints of the provider could not be fetched
        /// </summary>
        EndpointsUnavailable,
        /// <summary>
        /// Receiving the redirect could not be started, e.g. because the port is in use or no RedirectURI is set for deep links
        /// </summary>
        RedirectReceiverFailed,
        /// <summary>
        /// The redirect contained an error, e.g. access_denied if the user cancelled the login
        /// </summary>
        ProviderError,
        /// <summary>
        /// The redirect did not contain an authorization code (or, for the implicit flow, an access token)
        /// </summary>
        MissingAuthorizationCode,
        /// <summary>
        /// The request to the token endpoint failed; see <see cref="LoginFailedEventArgs.TokenRequest"/> for details
        /// </summary>
        TokenRequestFailed,
        /// <summary>
        /// An unexpected exception occurred while opening the login page or processing the redirect
        /// </summary>
        UnexpectedException,
        /// <summary>
        /// The login was cancelled by the caller's token, by CancelLogin or because a new login attempt replaced it
        /// </summary>
        Cancelled,
        /// <summary>
        /// The login did not finish within the configured LoginTimeout
        /// </summary>
        Timeout
    }
}

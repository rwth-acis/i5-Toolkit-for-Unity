namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// The reason why a login attempt failed
    /// </summary>
    public enum LoginFailureReason
    {
        /// <summary>
        /// The OIDC provider or the redirect server listener is not set
        /// </summary>
        ConfigurationError,
        /// <summary>
        /// The endpoints of the provider could not be fetched
        /// </summary>
        EndpointsUnavailable,
        /// <summary>
        /// The server that listens for the redirect could not be started, e.g. because the port is in use
        /// </summary>
        RedirectServerFailed,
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
        UnexpectedException
    }
}

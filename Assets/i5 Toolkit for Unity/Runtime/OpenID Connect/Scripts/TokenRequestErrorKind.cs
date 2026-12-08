namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Describes why a request to the token endpoint failed
    /// </summary>
    public enum TokenRequestErrorKind
    {
        /// <summary>
        /// No error; the request was successful
        /// </summary>
        None,
        /// <summary>
        /// The provider has no client data (client ID and secret), so no request could be sent
        /// </summary>
        MissingClientData,
        /// <summary>
        /// No response was received, e.g. because the device is offline or the server is unreachable
        /// </summary>
        NetworkError,
        /// <summary>
        /// The server answered with an HTTP error status that does not contain an OAuth error
        /// </summary>
        HttpError,
        /// <summary>
        /// The provider rejected the request with an OAuth error, e.g. invalid_grant or invalid_client
        /// </summary>
        ProviderError,
        /// <summary>
        /// The answer of the server could not be parsed
        /// </summary>
        InvalidResponse,
        /// <summary>
        /// The request was successful but the answer did not contain an access token
        /// </summary>
        MissingAccessToken,
        /// <summary>
        /// The reason is not known, e.g. for providers that only implement the obsolete token method
        /// </summary>
        Unknown
    }
}

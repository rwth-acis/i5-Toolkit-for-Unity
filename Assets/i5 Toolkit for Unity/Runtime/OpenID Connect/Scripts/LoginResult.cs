using System;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
    /// <summary>
    /// Result of a login attempt that was started with <see cref="IOpenIDConnectService.LoginAsync"/>.
    /// Contains the tokens if the login was successful; otherwise it describes why the login failed.
    /// </summary>
    public class LoginResult
    {
        /// <summary>
        /// True if the login was successful
        /// </summary>
        public bool Success { get; }

        /// <summary>
        /// The tokens that were issued for the user; only set if the login was successful
        /// </summary>
        public OidcTokens Tokens { get; }

        /// <summary>
        /// Describes why the login failed; only set if the login failed.
        /// This is the same instance that was passed to the LoginFailed event.
        /// </summary>
        public LoginFailedEventArgs Failure { get; }

        private LoginResult(bool success, OidcTokens tokens, LoginFailedEventArgs failure)
        {
            Success = success;
            Tokens = tokens;
            Failure = failure;
        }

        /// <summary>
        /// Creates a result for a successful login
        /// </summary>
        /// <param name="tokens">The tokens that were issued for the user; must not be null</param>
        /// <returns>Returns the successful result</returns>
        /// <exception cref="ArgumentNullException">Thrown if the tokens are null</exception>
        public static LoginResult Succeeded(OidcTokens tokens)
        {
            if (tokens == null)
            {
                throw new ArgumentNullException(nameof(tokens));
            }
            return new LoginResult(true, tokens, null);
        }

        /// <summary>
        /// Creates a result for a failed login
        /// </summary>
        /// <param name="failure">Describes why the login failed; must not be null</param>
        /// <returns>Returns the failed result</returns>
        /// <exception cref="ArgumentNullException">Thrown if the failure is null</exception>
        public static LoginResult Failed(LoginFailedEventArgs failure)
        {
            if (failure == null)
            {
                throw new ArgumentNullException(nameof(failure));
            }
            return new LoginResult(false, null, failure);
        }

        /// <summary>
        /// Returns a short description of the result
        /// </summary>
        /// <returns>Returns "Login successful" or the failure message</returns>
        public override string ToString()
        {
            return Success ? "Login successful" : Failure.Message;
        }
    }
}

using i5.Toolkit.Core.ServiceCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
	/// <summary>
	/// Interface of the OpenID Connect service which logs users in via an OpenID Connect provider
	/// </summary>
	public interface IOpenIDConnectService
	{
		/// <summary>
		/// The access token of the logged in user; null if no user is logged in
		/// </summary>
		string AccessToken { get; }

		/// <summary>
		/// The tokens that were issued for the logged in user; null if no user is logged in
		/// </summary>
		OidcTokens Tokens { get; }

		/// <summary>
		/// Is true if the user of the application is currently logged in
		/// </summary>
		bool IsLoggedIn { get; }

		/// <summary>
		/// The provider that should be used for the OpenID Connect procedure
		/// </summary>
		IOidcProvider OidcProvider { get; set; }

		/// <summary>
		/// The redirect URI of the app; must match the registered URI scheme on deep link platforms,
		/// optional page that is shown after the login on Editor and standalone platforms
		/// </summary>
		string RedirectURI { get; set; }

		/// <summary>
		/// The scopes that the user must agree to
		/// </summary>
		string[] Scopes { get; set; }

		/// <summary>
		/// The receiver that waits for the redirect of the provider
		/// </summary>
		IRedirectReceiver RedirectReceiver { get; set; }

		/// <summary>
		/// If set, a login attempt that is not completed within this time ends with <see cref="LoginFailureReason.Timeout"/>
		/// </summary>
		TimeSpan? LoginTimeout { get; set; }

		/// <summary>
		/// Event which is raised once the login was successfully completed;
		/// it is raised on the main thread before the task of <see cref="LoginAsync"/> completes
		/// </summary>
		event EventHandler<LoginCompletedEventArgs> LoginCompleted;

		/// <summary>
		/// Event which is raised if a login attempt failed, e.g. because the user cancelled the login or the token request failed.
		/// Every login attempt ends in either <see cref="LoginCompleted"/> or this event.
		/// It is raised on the main thread before the task of <see cref="LoginAsync"/> completes.
		/// The error is also logged.
		/// </summary>
		event EventHandler<LoginFailedEventArgs> LoginFailed;

		/// <summary>
		/// Event which is raised once the logout was completed
		/// </summary>
		event EventHandler LogoutCompleted;

		/// <summary>
		/// Checks if the access token is valid
		/// </summary>
		/// <returns>Returns true if the access token could be verified at the provider</returns>
		Task<bool> CheckAccessToken();

		/// <summary>
		/// Called by the service manager once the service is unregistered
		/// </summary>
		void Cleanup();

		/// <summary>
		/// Gets the user's information
		/// </summary>
		/// <returns>Returns user data from the OIDC provider</returns>
		Task<IUserInfo> GetUserDataAsync();

		/// <summary>
		/// Initialization which is called by the service manager once the service is registered
		/// </summary>
		/// <param name="owner">The service manager that owns this service</param>
		void Initialize(IServiceManager owner);

		/// <summary>
		/// Directly sets the access token and triggers the login event
		/// </summary>
		/// <param name="accessToken">The access token</param>
		void LoginWithAccessToken(string accessToken);

		/// <summary>
		/// Logs the user out
		/// </summary>
		void Logout();

		/// <summary>
		/// Runs a whole login attempt: opens the login page in the system's default browser,
		/// waits for the redirect and requests the tokens.
		/// Never throws; every call ends in exactly one result which is also raised as
		/// <see cref="LoginCompleted"/> or <see cref="LoginFailed"/>.
		/// Cancellation (token, <see cref="CancelLogin"/>, a new attempt) ends with <see cref="LoginFailureReason.Cancelled"/>,
		/// an elapsed <see cref="LoginTimeout"/> with <see cref="LoginFailureReason.Timeout"/>.
		/// </summary>
		/// <param name="cancellationToken">Token to cancel the login attempt</param>
		/// <returns>Returns the result of the login attempt</returns>
		Task<LoginResult> LoginAsync(CancellationToken cancellationToken = default);

		/// <summary>
		/// Cancels the pending login attempt, if there is one
		/// </summary>
		void CancelLogin();

	}
}
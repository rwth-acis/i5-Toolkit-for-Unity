using i5.Toolkit.Core.DeepLinkAPI;
using i5.Toolkit.Core.ServiceCore;
using System;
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
		/// The deep linking service that is used to receive the redirect of native apps
		/// </summary>
		IDeepLinkingService DeepLinker { get; set; }

		/// <summary>
		/// Is true if the user of the application is currently logged in
		/// </summary>
		bool IsLoggedIn { get; }

		/// <summary>
		/// The provider that should be used for the OpenID Connect procedure
		/// </summary>
		IOidcProvider OidcProvider { get; set; }

		/// <summary>
		/// The URI which should be shown to the user after the login
		/// </summary>
		string RedirectURI { get; set; }

		/// <summary>
		/// The scopes that the user must agree to
		/// </summary>
		string[] Scopes { get; set; }

		/// <summary>
		/// A server listener implementation that listens for the redirect
		/// </summary>
		IRedirectServerListener ServerListener { get; set; }

		/// <summary>
		/// Event which is raised once the login was successfully completed
		/// </summary>
		event EventHandler<LoginCompletedEventArgs> LoginCompleted;

		/// <summary>
		/// Event which is raised if a login attempt failed, e.g. because the user cancelled the login or the token request failed.
		/// Every login attempt ends in either <see cref="LoginCompleted"/> or this event.
		/// For failures that are detected when the redirect is processed, the event is raised on the main thread;
		/// for failures in <see cref="OpenLoginPageAsync"/> it is raised in the caller's context.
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
		/// Handles the activation by deep links
		/// </summary>
		/// <param name="deepLinkArgs">The parameters of the deep link activation</param>
		void HandleActivation(DeepLinkArgs deepLinkArgs);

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
		/// Opens a login page in the system's default browser so that the user can log in
		/// </summary>
		Task OpenLoginPageAsync();

		/// <summary>
		/// Called by the server listener once a redirect was received
		/// </summary>
		/// <param name="sender">The sender of the event</param>
		/// <param name="e">The arguments of the redirect event</param>
		void ServerListener_RedirectReceived(object sender, RedirectReceivedEventArgs e);
	}
}
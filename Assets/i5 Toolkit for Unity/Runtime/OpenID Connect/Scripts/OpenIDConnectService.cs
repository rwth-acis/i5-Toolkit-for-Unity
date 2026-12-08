using AOT;
using i5.Toolkit.Core.DeepLinkAPI;
using i5.Toolkit.Core.ServiceCore;
using i5.Toolkit.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Scripting;

#if ENABLE_WINMD_SUPPORT && UNITY_WSA
using Windows.ApplicationModel.Activation;
#endif

namespace i5.Toolkit.Core.OpenIDConnectClient
{
	/// <summary>
	/// Service that implements the OpenID Connect authentification
	/// </summary>
	public class OpenIDConnectService : IUpdateableService, IOpenIDConnectService
	{
		/// <summary>
		/// List of scopes that the user must agree to and which give the client access to specific data
		/// </summary>
		public string[] Scopes { get; set; } = new string[] { "openid", "profile", "email" };

		/// <summary>
		/// The tokens that were issued for the logged in user (access token, ID token, refresh token, expiry time and scopes)
		/// Is null if no user is logged in
		/// </summary>
		public OidcTokens Tokens { get; private set; }

		/// <summary>
		/// The access token of the logged in user
		/// Use this token to access data about the user or to access protected Web resources
		/// Is null if no user is logged in
		/// </summary>
		public string AccessToken => Tokens?.AccessToken;

		/// <summary>
		/// Is true if the user of the application is currently logged in
		/// </summary>
		public bool IsLoggedIn { get => !string.IsNullOrEmpty(AccessToken); }

		/// <summary>
		/// The URI which should be shown to the user after the login
		/// For UWP and Android apps, change the Uri schema to something unique
		/// and also change it in the project settings
		/// This way, the app will be opened again on the redirect.
		/// If this URI is not set, a standard page is shown.
		/// </summary>
		public string RedirectURI { get; set; }

		/// <summary>
		/// The provider that should be used for the OpenID Connect procedure
		/// </summary>
		public IOidcProvider OidcProvider { get; set; }

		/// <summary>
		/// A server listener implementation that listens for the redirect
		/// </summary>
		public IRedirectServerListener ServerListener { get; set; }

		/// <summary>
		/// If set to true, the Update method will be executed every frame
		/// </summary>
		public bool Enabled { get; set; }

		/// <summary>
		/// Event which is raised once the login was successfully completed
		/// </summary>
		public event EventHandler<LoginCompletedEventArgs> LoginCompleted;
		/// <summary>
		/// Event which is raised if a login attempt failed, e.g. because the user cancelled the login or the token request failed.
		/// Every login attempt ends in either <see cref="LoginCompleted"/> or this event.
		/// For failures that are detected when the redirect is processed, the event is raised on the main thread;
		/// for failures in <see cref="OpenLoginPageAsync"/> it is raised in the caller's context.
		/// The error is also logged.
		/// </summary>
		public event EventHandler<LoginFailedEventArgs> LoginFailed;
		/// <summary>
		/// Event which is reaised once the logout was completed
		/// </summary>
		public event EventHandler LogoutCompleted;

		// Cached event arguments of the last received redirect
		private RedirectReceivedEventArgs eventArgs;

		/// <summary>
		/// This service has its own private instance of a deep linking service
		/// </summary>
		public IDeepLinkingService DeepLinker { get; set; } = new OpenIDConnectDeepLinker();

		/// <summary>
		/// Handles the activation by deep links
		/// Allows both the login path, e.g. i5:/login or i5:/ for backwards compatibility.
		/// </summary>
		/// <param name="deepLinkArgs">The parameters of the deep link activation</param>
		[DeepLink("login")]
		[DeepLink("")]
		[Preserve]
		public void HandleActivation(DeepLinkArgs deepLinkArgs)
		{
			ServerListener_RedirectReceived(
					this,
					new RedirectReceivedEventArgs(deepLinkArgs.Parameters, RedirectURI));
		}

		/// <summary>
		/// Creates a new instance of the OpenID Connect service
		/// </summary>
		public OpenIDConnectService()
		{
			ServerListener = new RedirectServerListener();
		}

		/// <summary>
		/// Initialization which is called by the server manager once the service is registered
		/// </summary>
		/// <param name="owner">The service manager that owns this service</param>
		public void Initialize(IServiceManager owner)
		{
			DeepLinker.Initialize(owner);
			DeepLinker.AddDeepLinkListener(this);
		}

		/// <summary>
		/// Called by the service manager once the service is unregistered
		/// Stops the server if it is running and logs the user out
		/// </summary>
		public void Cleanup()
		{
			if (ServerListener.ServerActive)
			{
				ServerListener.StopServerImmediately();
			}

			if (IsLoggedIn)
			{
				Logout();
			}

			DeepLinker.RemoveDeepLinkListener(this);
			DeepLinker.Cleanup();
		}

		/// <summary>
		/// Opens a login page in the system's default browser so that the user can log in
		/// Requires a configured OpenID Connect provider
		/// </summary>
		public async Task OpenLoginPageAsync()
		{
			if (OidcProvider == null)
			{
				RaiseLoginFailed(new LoginFailedEventArgs(LoginFailureReason.ConfigurationError,
					"OIDC provider is not set. Please set the OIDC provider before accessing the OIDC workflow."));
				return;
			}

			try
			{
				EndpointsData endpoints = await OidcProvider.InitializeEndpointsAsync();
				if (endpoints == null || string.IsNullOrEmpty(endpoints.authorization_endpoint))
				{
					RaiseLoginFailed(new LoginFailedEventArgs(LoginFailureReason.EndpointsUnavailable,
						"The endpoints of the OpenID Connect provider could not be fetched. Check the provider's server name and the network connection."));
					return;
				}
			}
			catch (Exception e)
			{
				RaiseLoginFailed(new LoginFailedEventArgs(LoginFailureReason.EndpointsUnavailable,
					"The endpoints of the OpenID Connect provider could not be fetched: " + e.Message, exception: e));
				return;
			}

			// for all non-native apps: create a listener server
#if UNITY_EDITOR || UNITY_STANDALONE

			if (ServerListener == null)
			{
				RaiseLoginFailed(new LoginFailedEventArgs(LoginFailureReason.ConfigurationError,
					"Redirect server listener is not set. Please set it before accessing the OIDC workflow."));
				return;
			}

			if (ServerListener.ServerActive)
			{
				TryOpenLoginPage(ServerListener.ListeningUri, false);
			}
			else
			{
				if (string.IsNullOrEmpty(ServerListener.ListeningUri))
				{
					ServerListener.GenerateListeningUri();
				}
				string urlStart = "<html><head>";
				string customAdditionalRedirect = "";
				if (!string.IsNullOrEmpty(RedirectURI))
				{
					customAdditionalRedirect = string.Format("<meta http-equiv=\"Refresh\" content=\"0; url = {0}\" />"
						, RedirectURI);
				}
				string urlEnd = "</head><body>Please return to the app</body></html>";
				ServerListener.ResponseString = urlStart + customAdditionalRedirect + urlEnd;
				ServerListener.RedirectReceived += ServerListener_RedirectReceived;
				try
				{
					ServerListener.StartServer();
				}
				catch (Exception e)
				{
					ServerListener.RedirectReceived -= ServerListener_RedirectReceived;
					RaiseLoginFailed(new LoginFailedEventArgs(LoginFailureReason.RedirectServerFailed,
						"The server that listens for the redirect could not be started: " + e.Message, exception: e));
					return;
				}

				TryOpenLoginPage(ServerListener.ListeningUri, true);
			}

			// for native apps use deep linking
#elif UNITY_IOS || UNITY_ANDROID || UNITY_WSA || UNITY_VISIONOS
			TryOpenLoginPage(RedirectURI, false);

			// unsupported platforms get an error message
#else
			throw new PlatformNotSupportedException("This platform is not supported.");
#endif
		}

		/// <summary>
		/// Opens the login page of the provider; failures are reported as a failed login
		/// </summary>
		/// <param name="redirectUri">The URI to which the provider should redirect after the login</param>
		/// <param name="serverStartedByThisAttempt">If true, the redirect server is stopped again if opening the page fails</param>
		private void TryOpenLoginPage(string redirectUri, bool serverStartedByThisAttempt)
		{
			try
			{
				OidcProvider.OpenLoginPage(Scopes, redirectUri);
			}
			catch (Exception e)
			{
				if (serverStartedByThisAttempt && ServerListener != null)
				{
					ServerListener.RedirectReceived -= ServerListener_RedirectReceived;
					if (ServerListener.ServerActive)
					{
						ServerListener.StopServerImmediately();
					}
				}
				RaiseLoginFailed(new LoginFailedEventArgs(LoginFailureReason.UnexpectedException,
					"An exception occurred while opening the login page: " + e.Message, exception: e));
			}
		}

		/// <summary>
		/// Called by the server listener once a redirect was received
		/// </summary>
		/// <param name="sender">The sender of the event</param>
		/// <param name="e">The arguments of the redirect event</param>
		public void ServerListener_RedirectReceived(object sender, RedirectReceivedEventArgs e)
		{
			if (ServerListener != null)
			{
				ServerListener.RedirectReceived -= ServerListener_RedirectReceived;
			}
			eventArgs = e;
			// this method is executed by the thread that raised the event - the server's thread
			// enable the processing of the Update method so that we process the redirect on the main thread
			Enabled = true;
		}

		/// <summary>
		/// Logs the user out
		/// </summary>
		public void Logout()
		{
			Tokens = null;
			LogoutCompleted?.Invoke(this, EventArgs.Empty);
		}

		/// <summary>
		/// Checks if the access token is valid
		/// </summary>
		/// <returns>Returns true if the access token could be verified at the provider</returns>
		public async Task<bool> CheckAccessToken()
		{
			if (!IsLoggedIn)
			{
				i5Debug.LogWarning("Access token not valid because user is not logged in.", this);
				return false;
			}
			IUserInfo userInfo = await GetUserDataAsync();
			return userInfo != null;
		}

		/// <summary>
		/// Gets the user's information
		/// </summary>
		/// <returns>Returns user data from the OIDC provider</returns>
		public async Task<IUserInfo> GetUserDataAsync()
		{
			if (!IsLoggedIn)
			{
				i5Debug.LogError("Please log in first before accessing user data", this);
				return null;
			}
			if (OidcProvider == null)
			{
				i5Debug.LogError("OIDC provider is not set. Please set the OIDC provider before accessing the OIDC workflow.", this);
				return null;
			}
			await OidcProvider.InitializeEndpointsAsync();
			return await OidcProvider.GetUserInfoAsync(AccessToken);
		}

		/// <summary>
		/// Called each frame by the service manager
		/// Handles the redirect processing on the main thread
		/// </summary>
		public async void Update()
		{
			// take the cached redirect and clear it in one step so that it is processed exactly once
			// and a redirect that arrives during the processing is not overwritten
			RedirectReceivedEventArgs args = Interlocked.Exchange(ref eventArgs, null);
			if (args == null)
			{
				return;
			}

			// disable immediately again so that we do not execute this part here multiple times
			// as long as the first operation takes to finish
			Enabled = false;

			await ProcessRedirectAsync(args);
		}

		/// <summary>
		/// Processes a received redirect: either logs the user in or raises the LoginFailed event.
		/// Does not throw.
		/// </summary>
		/// <param name="args">The arguments of the received redirect</param>
		private async Task ProcessRedirectAsync(RedirectReceivedEventArgs args)
		{
			OidcTokens newTokens = null;
			try
			{
				if (OidcProvider == null)
				{
					RaiseLoginFailed(new LoginFailedEventArgs(LoginFailureReason.ConfigurationError,
						"OIDC provider is not set. Please set the OIDC provider before accessing the OIDC workflow."));
					return;
				}

				if (OidcProvider.ParametersContainError(args.RedirectParameters, out string errorMessage))
				{
					string errorDescription = null;
					if (args.RedirectParameters != null
						&& args.RedirectParameters.TryGetValue("error_description", out string description))
					{
						errorDescription = description;
					}
					RaiseLoginFailed(new LoginFailedEventArgs(LoginFailureReason.ProviderError,
						"Error: " + errorMessage + (string.IsNullOrEmpty(errorDescription) ? "" : " (" + errorDescription + ")"),
						errorMessage, errorDescription));
					return;
				}

				if (OidcProvider.AuthorizationFlow == AuthorizationFlow.AUTHORIZATION_CODE)
				{
					string authorizationCode = OidcProvider.GetAuthorizationCode(args.RedirectParameters);
					if (string.IsNullOrEmpty(authorizationCode))
					{
						RaiseLoginFailed(new LoginFailedEventArgs(LoginFailureReason.MissingAuthorizationCode,
							"The redirect did not contain an authorization code."));
						return;
					}

					TokenRequestResult result = await OidcProvider.RequestTokensAsync(authorizationCode, args.RedirectUri);
					if (result == null || !result.Success)
					{
						RaiseLoginFailed(new LoginFailedEventArgs(LoginFailureReason.TokenRequestFailed,
							"The token request failed" + (result == null ? "." : ": " + result.Message),
							tokenRequest: result));
						return;
					}
					newTokens = OidcTokens.FromAuthorizationAnswer(result.Answer, DateTime.UtcNow);
				}
				else
				{
					string token = OidcProvider.GetAccessToken(args.RedirectParameters);
					if (string.IsNullOrEmpty(token))
					{
						RaiseLoginFailed(new LoginFailedEventArgs(LoginFailureReason.MissingAuthorizationCode,
							"The redirect did not contain an access token."));
						return;
					}
					newTokens = new OidcTokens(token);
				}
			}
			catch (Exception e)
			{
				RaiseLoginFailed(new LoginFailedEventArgs(LoginFailureReason.UnexpectedException,
					"An exception occurred while processing the login redirect: " + e.Message, exception: e));
				return;
			}

			// raised outside of the try block: an exception of a subscriber is not a failed login
			Tokens = newTokens;
			LoginCompleted?.Invoke(this, new LoginCompletedEventArgs(Tokens));
		}

		/// <summary>
		/// Logs the error and raises the LoginFailed event
		/// </summary>
		/// <param name="args">The arguments that describe the failure</param>
		private void RaiseLoginFailed(LoginFailedEventArgs args)
		{
			i5Debug.LogError(args.Message, this);
			LoginFailed?.Invoke(this, args);
		}

		/// <summary>
		/// Directly sets the access token and triggers the login event
		/// Can be used to log in a user again with the same access token after initially logging out
		/// </summary>
		/// <param name="accessToken"></param>
		/// <returns></returns>
		public void LoginWithAccessToken(string accessToken)
		{
			Tokens = string.IsNullOrEmpty(accessToken) ? null : new OidcTokens(accessToken);
			if (Tokens != null)
			{
				LoginCompleted?.Invoke(this, new LoginCompletedEventArgs(Tokens));
			}
			else
			{
				i5Debug.LogError("An empty access token was passed to the service.", this);
			}
		}
	}
}

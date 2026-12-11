using i5.Toolkit.Core.ServiceCore;
using i5.Toolkit.Core.Utilities;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace i5.Toolkit.Core.OpenIDConnectClient
{
	/// <summary>
	/// Service that implements the OpenID Connect authentification
	/// </summary>
	public class OpenIDConnectService : IService, IOpenIDConnectService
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
		/// The redirect URI of the app.
		/// On platforms that use deep links (Android, iOS, visionOS, UWP), it must match the URI scheme that is registered
		/// in the project settings and at the provider; only deep links that match it are accepted.
		/// On Editor and standalone platforms it is optional: if it is set, the browser is forwarded to it after the login
		/// so that a registered app can be brought to the front again. If it is not set, a standard page is shown.
		/// </summary>
		public string RedirectURI { get; set; }

		/// <summary>
		/// The provider that should be used for the OpenID Connect procedure
		/// </summary>
		public IOidcProvider OidcProvider { get; set; }

		/// <summary>
		/// The receiver that waits for the redirect of the provider.
		/// By default, this is a <see cref="LoopbackRedirectReceiver"/> in the Editor and in standalone apps
		/// and a <see cref="DeepLinkRedirectReceiver"/> on native platforms.
		/// </summary>
		public IRedirectReceiver RedirectReceiver { get; set; }

		/// <summary>
		/// If set, a login attempt that is not completed within this time ends with <see cref="LoginFailureReason.Timeout"/>.
		/// The default is null: the attempt waits until the redirect arrives or it is cancelled.
		/// </summary>
		public TimeSpan? LoginTimeout { get; set; }

		/// <summary>
		/// Event which is raised once the login was successfully completed.
		/// It is raised on the main thread before the task of <see cref="LoginAsync"/> completes.
		/// </summary>
		public event EventHandler<LoginCompletedEventArgs> LoginCompleted;
		/// <summary>
		/// Event which is raised if a login attempt failed, e.g. because the user cancelled the login or the token request failed.
		/// Every login attempt ends in either <see cref="LoginCompleted"/> or this event.
		/// It is raised on the main thread before the task of <see cref="LoginAsync"/> completes.
		/// The error is also logged.
		/// </summary>
		public event EventHandler<LoginFailedEventArgs> LoginFailed;
		/// <summary>
		/// Event which is reaised once the logout was completed
		/// </summary>
		public event EventHandler LogoutCompleted;

		// state of the login attempt that currently waits for its result
		private class PendingLogin
		{
			public CancellationTokenSource Cts = new CancellationTokenSource();
			public CancellationTokenSource TimeoutCts;
			// the timeout this attempt was started with; LoginTimeout may change while it waits
			public TimeSpan? Timeout;
			public CancellationTokenSource LinkedCts;
			public LoginFailureReason CancelReason = LoginFailureReason.Cancelled;
			public string CancelMessage = "The login was cancelled.";

			public void Cancel(LoginFailureReason reason, string message)
			{
				CancelReason = reason;
				CancelMessage = message;
				try
				{
					Cts.Cancel();
				}
				catch (ObjectDisposedException)
				{
					// the attempt already ended
				}
			}

			public void Dispose()
			{
				LinkedCts?.Dispose();
				TimeoutCts?.Dispose();
				Cts.Dispose();
			}
		}

		private PendingLogin pendingLogin;

		// the context of the main thread; LoginAsync continues there
		private SynchronizationContext mainContext;

		/// <summary>
		/// Creates a new instance of the OpenID Connect service
		/// </summary>
		public OpenIDConnectService()
		{
#if UNITY_EDITOR || UNITY_STANDALONE
			RedirectReceiver = new LoopbackRedirectReceiver();
#elif UNITY_IOS || UNITY_ANDROID || UNITY_WSA || UNITY_VISIONOS
			RedirectReceiver = new DeepLinkRedirectReceiver();
#else
			RedirectReceiver = null; // unsupported platform: LoginAsync fails with a configuration error
#endif
		}

		/// <summary>
		/// Initialization which is called by the server manager once the service is registered
		/// </summary>
		/// <param name="owner">The service manager that owns this service</param>
		public void Initialize(IServiceManager owner)
		{
			mainContext = SynchronizationContext.Current;
			if (RedirectReceiver is DeepLinkRedirectReceiver deepLinkReceiver)
			{
				deepLinkReceiver.WarnIfStartedByRedirect(RedirectURI);
			}
		}

		/// <summary>
		/// Called by the service manager once the service is unregistered
		/// Cancels a pending login attempt and logs the user out
		/// </summary>
		public void Cleanup()
		{
			pendingLogin?.Cancel(LoginFailureReason.Cancelled, "The login was cancelled because the service was cleaned up.");

			if (IsLoggedIn)
			{
				Logout();
			}
		}

		/// <summary>
		/// Cancels the pending login attempt, if there is one.
		/// The attempt ends with <see cref="LoginFailureReason.Cancelled"/>.
		/// </summary>
		public void CancelLogin()
		{
			pendingLogin?.Cancel(LoginFailureReason.Cancelled, "The login was cancelled.");
		}

		/// <summary>
		/// Runs a whole login attempt: opens the login page in the system's default browser,
		/// waits for the redirect of the provider and requests the tokens.
		/// Requires a configured OpenID Connect provider.
		/// This method never throws: every call ends in exactly one result, which is also raised as
		/// <see cref="LoginCompleted"/> or <see cref="LoginFailed"/> before the task completes.
		/// If the token is cancelled, <see cref="CancelLogin"/> is called, <see cref="Cleanup"/> is called or a new attempt
		/// is started before the attempt completes, the result is a failure with <see cref="LoginFailureReason.Cancelled"/>;
		/// if <see cref="LoginTimeout"/> elapses, it is <see cref="LoginFailureReason.Timeout"/>.
		/// This also applies during the token request: tokens that arrive after the cancellation are discarded.
		/// Starting a new attempt cancels a pending one.
		/// The task continues on the main thread.
		/// </summary>
		/// <param name="cancellationToken">Token to cancel the login attempt</param>
		/// <returns>Returns the result of the login attempt</returns>
		public async Task<LoginResult> LoginAsync(CancellationToken cancellationToken = default)
		{
			LoginResult result;
			PendingLogin attempt = null;
			try
			{
				await SwitchToMainContextAsync();

				pendingLogin?.Cancel(LoginFailureReason.Cancelled, "The login was replaced by a new login attempt.");
				attempt = new PendingLogin();
				pendingLogin = attempt;
				attempt.Timeout = LoginTimeout;
				if (attempt.Timeout.HasValue)
				{
					attempt.TimeoutCts = new CancellationTokenSource(attempt.Timeout.Value);
					attempt.LinkedCts = CancellationTokenSource.CreateLinkedTokenSource(
						cancellationToken, attempt.Cts.Token, attempt.TimeoutCts.Token);
				}
				else
				{
					attempt.LinkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, attempt.Cts.Token);
				}

				result = await RunLoginAsync(attempt);
			}
			catch (Exception e)
			{
				result = Fail(LoginFailureReason.UnexpectedException,
					"An unexpected exception occurred during the login: " + e.Message, exception: e);
			}
			finally
			{
				if (attempt != null)
				{
					if (ReferenceEquals(pendingLogin, attempt))
					{
						pendingLogin = null;
					}
					attempt.Dispose();
				}
			}

			Complete(result);
			return result;
		}

		/// <summary>
		/// Makes sure that the code after the call runs on the main thread's context
		/// </summary>
		private Task SwitchToMainContextAsync()
		{
			if (mainContext == null || SynchronizationContext.Current == mainContext)
			{
				return Task.CompletedTask;
			}
			// the continuation runs inline on the thread that completes the task, i.e. the main thread
			TaskCompletionSource<bool> switched = new TaskCompletionSource<bool>();
			mainContext.Post(_ => switched.TrySetResult(true), null);
			return switched.Task;
		}

		/// <summary>
		/// Runs the steps of one login attempt. Does not raise events.
		/// </summary>
		private async Task<LoginResult> RunLoginAsync(PendingLogin attempt)
		{
			CancellationToken token = attempt.LinkedCts.Token;

			if (OidcProvider == null)
			{
				return Fail(LoginFailureReason.ConfigurationError,
					"OIDC provider is not set. Please set the OIDC provider before accessing the OIDC workflow.");
			}

			try
			{
				EndpointsData endpoints = await OidcProvider.InitializeEndpointsAsync();
				if (endpoints == null || string.IsNullOrEmpty(endpoints.authorization_endpoint))
				{
					return Fail(LoginFailureReason.EndpointsUnavailable,
						"The endpoints of the OpenID Connect provider could not be fetched. Check the provider's server name and the network connection.");
				}
			}
			catch (Exception e)
			{
				return Fail(LoginFailureReason.EndpointsUnavailable,
					"The endpoints of the OpenID Connect provider could not be fetched: " + e.Message, exception: e);
			}

			if (token.IsCancellationRequested)
			{
				return CancelledResult(attempt);
			}

			if (RedirectReceiver == null)
			{
				return Fail(LoginFailureReason.ConfigurationError,
					"No redirect receiver is available for this platform. Please set the RedirectReceiver before accessing the OIDC workflow.");
			}

			IRedirectSession session;
			try
			{
				session = RedirectReceiver.StartReceiving(RedirectURI);
			}
			catch (Exception e)
			{
				return Fail(LoginFailureReason.RedirectReceiverFailed,
					"Receiving the redirect could not be started: " + e.Message, exception: e);
			}

			using (session)
			{
				try
				{
					OidcProvider.OpenLoginPage(Scopes, session.RedirectUri);
				}
				catch (Exception e)
				{
					return Fail(LoginFailureReason.UnexpectedException,
						"An exception occurred while opening the login page: " + e.Message, exception: e);
				}

				if (token.IsCancellationRequested)
				{
					return CancelledResult(attempt);
				}

				RedirectReceivedEventArgs args;
				try
				{
					args = await session.WaitForRedirectAsync(token);
				}
				catch (OperationCanceledException)
				{
					return CancelledResult(attempt);
				}
				catch (Exception e)
				{
					return Fail(LoginFailureReason.UnexpectedException,
						"An exception occurred while waiting for the login redirect: " + e.Message, exception: e);
				}

				LoginResult result = await ProcessRedirectAsync(args);
				// a cancellation during the token exchange discards the tokens: the caller (or a newer attempt,
				// or Cleanup) has moved on, so this attempt must not log the user in any more
				if (result.Success && token.IsCancellationRequested)
				{
					return CancelledResult(attempt);
				}
				return result;
			}
		}

		/// <summary>
		/// Creates the failed result for an attempt that was cancelled or timed out
		/// </summary>
		private LoginResult CancelledResult(PendingLogin attempt)
		{
			// a cancellation by the service (CancelLogin, new attempt, Cleanup) wins over the timeout;
			// if neither triggered, the caller's token was cancelled
			if (!attempt.Cts.IsCancellationRequested && attempt.TimeoutCts != null && attempt.TimeoutCts.IsCancellationRequested)
			{
				return Fail(LoginFailureReason.Timeout,
					"The login was not completed within " + attempt.Timeout.Value.TotalSeconds + " seconds.");
			}
			if (attempt.Cts.IsCancellationRequested)
			{
				return Fail(attempt.CancelReason, attempt.CancelMessage);
			}
			return Fail(LoginFailureReason.Cancelled, "The login was cancelled.");
		}

		private static LoginResult Fail(LoginFailureReason reason, string message, string providerError = null,
			string providerErrorDescription = null, TokenRequestResult tokenRequest = null, Exception exception = null)
		{
			return LoginResult.Failed(new LoginFailedEventArgs(reason, message, providerError,
				providerErrorDescription, tokenRequest, exception));
		}

		/// <summary>
		/// Raises the event that belongs to the result; an exception of a subscriber does not change the result
		/// </summary>
		private void Complete(LoginResult result)
		{
			if (result.Success)
			{
				Tokens = result.Tokens;
				Raise(LoginCompleted, new LoginCompletedEventArgs(result.Tokens));
			}
			else
			{
				if (result.Failure.Reason == LoginFailureReason.Cancelled)
				{
					i5Debug.LogWarning(result.Failure.Message, this);
				}
				else
				{
					i5Debug.LogError(result.Failure.Message, this);
				}
				Raise(LoginFailed, result.Failure);
			}
		}

		private void Raise<T>(EventHandler<T> handler, T args)
		{
			if (handler == null)
			{
				return;
			}
			foreach (Delegate subscriber in handler.GetInvocationList())
			{
				try
				{
					((EventHandler<T>)subscriber)(this, args);
				}
				catch (Exception e)
				{
					i5Debug.LogError("An exception occurred in an event handler: " + e, this);
				}
			}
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
		/// Processes a received redirect and returns either the tokens or the reason why the login failed.
		/// Does not throw and does not raise events.
		/// </summary>
		/// <param name="args">The arguments of the received redirect</param>
		private async Task<LoginResult> ProcessRedirectAsync(RedirectReceivedEventArgs args)
		{
			try
			{
				if (OidcProvider == null)
				{
					return Fail(LoginFailureReason.ConfigurationError,
						"OIDC provider is not set. Please set the OIDC provider before accessing the OIDC workflow.");
				}

				if (OidcProvider.ParametersContainError(args.RedirectParameters, out string errorMessage))
				{
					string errorDescription = null;
					if (args.RedirectParameters != null
						&& args.RedirectParameters.TryGetValue("error_description", out string description))
					{
						errorDescription = description;
					}
					return Fail(LoginFailureReason.ProviderError,
						"Error: " + errorMessage + (string.IsNullOrEmpty(errorDescription) ? "" : " (" + errorDescription + ")"),
						errorMessage, errorDescription);
				}

				if (OidcProvider.AuthorizationFlow == AuthorizationFlow.AUTHORIZATION_CODE)
				{
					string authorizationCode = OidcProvider.GetAuthorizationCode(args.RedirectParameters);
					if (string.IsNullOrEmpty(authorizationCode))
					{
						return Fail(LoginFailureReason.MissingAuthorizationCode,
							"The redirect did not contain an authorization code.");
					}

					TokenRequestResult result = await OidcProvider.RequestTokensAsync(authorizationCode, args.RedirectUri);
					if (result == null || !result.Success)
					{
						return Fail(LoginFailureReason.TokenRequestFailed,
							"The token request failed" + (result == null ? "." : ": " + result.Message),
							tokenRequest: result);
					}
					return LoginResult.Succeeded(OidcTokens.FromAuthorizationAnswer(result.Answer, DateTime.UtcNow));
				}
				else
				{
					string token = OidcProvider.GetAccessToken(args.RedirectParameters);
					if (string.IsNullOrEmpty(token))
					{
						return Fail(LoginFailureReason.MissingAuthorizationCode,
							"The redirect did not contain an access token.");
					}
					return LoginResult.Succeeded(new OidcTokens(token));
				}
			}
			catch (Exception e)
			{
				return Fail(LoginFailureReason.UnexpectedException,
					"An exception occurred while processing the login redirect: " + e.Message, exception: e);
			}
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
				Raise(LoginCompleted, new LoginCompletedEventArgs(Tokens));
			}
			else
			{
				i5Debug.LogError("An empty access token was passed to the service.", this);
			}
		}
	}
}

use std::collections::HashMap;
use std::io::{Read, Write};
use std::net::{TcpListener, TcpStream};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Mutex};
use std::thread;
use std::time::{Duration, Instant, SystemTime, UNIX_EPOCH};

use base64::engine::general_purpose::URL_SAFE_NO_PAD;
use base64::Engine;
use serde::{Deserialize, Serialize};
use sha2::{Digest, Sha256};
use tauri::State;
use url::Url;

const AUTHORIZATION_ENDPOINT: &str = "https://accounts.google.com/o/oauth2/v2/auth";
const TOKEN_ENDPOINT: &str = "https://oauth2.googleapis.com/token";
const CALLBACK_TIMEOUT: Duration = Duration::from_secs(180);
const MAX_CALLBACK_REQUEST_BYTES: usize = 16 * 1024;

#[derive(Default)]
pub struct GoogleOAuthState {
    attempts: Mutex<HashMap<String, Arc<OAuthAttempt>>>,
}

struct OAuthAttempt {
    cancelled: AtomicBool,
    result: Mutex<Option<Result<String, String>>>,
}

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
pub struct GoogleOAuthStart {
    attempt_id: String,
    authorization_url: String,
}

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
pub struct GoogleOAuthPoll {
    status: &'static str,
    id_token: Option<String>,
    message: Option<String>,
}

#[derive(Deserialize)]
struct GoogleTokenResponse {
    id_token: Option<String>,
}

#[derive(Deserialize)]
struct GoogleTokenErrorResponse {
    error: Option<String>,
    error_description: Option<String>,
}

#[derive(Deserialize)]
struct IdTokenClaims {
    iss: String,
    aud: serde_json::Value,
    exp: u64,
    nonce: String,
}

enum CallbackResult {
    Code(String),
    Denied,
    Failed(String),
}

#[tauri::command(rename_all = "camelCase")]
pub fn google_oauth_start(
    client_id: String,
    client_secret: String,
    state: State<'_, GoogleOAuthState>,
) -> Result<GoogleOAuthStart, String> {
    let client_id = client_id.trim().to_owned();
    let client_secret = client_secret.trim().to_owned();
    if client_id.is_empty()
        || client_id.len() > 300
        || !client_id.ends_with(".apps.googleusercontent.com")
        || client_secret.is_empty()
        || client_secret.len() > 500
    {
        return Err("Google sign-in credentials are not configured for this desktop build.".into());
    }

    let listener = TcpListener::bind(("127.0.0.1", 0))
        .map_err(|_| "Google sign-in could not start a secure local callback.".to_string())?;
    listener
        .set_nonblocking(true)
        .map_err(|_| "Google sign-in could not start a secure local callback.".to_string())?;
    let port = listener
        .local_addr()
        .map_err(|_| "Google sign-in could not start a secure local callback.".to_string())?
        .port();
    let redirect_uri = format!("http://127.0.0.1:{port}");

    let attempt_id = random_token(24)?;
    let oauth_state = random_token(32)?;
    let verifier = random_token(32)?;
    let nonce = random_token(32)?;
    let challenge = URL_SAFE_NO_PAD.encode(Sha256::digest(verifier.as_bytes()));
    let authorization_url =
        build_authorization_url(&client_id, &redirect_uri, &oauth_state, &nonce, &challenge)?;

    let attempt = Arc::new(OAuthAttempt {
        cancelled: AtomicBool::new(false),
        result: Mutex::new(None),
    });

    state
        .attempts
        .lock()
        .map_err(|_| "Google sign-in could not start. Please try again.".to_string())?
        .insert(attempt_id.clone(), Arc::clone(&attempt));

    let thread_attempt = Arc::clone(&attempt);
    let thread_client_id = client_id.clone();
    let thread_client_secret = client_secret.clone();
    let spawn_result = thread::Builder::new()
        .name("sectorum-google-oauth".into())
        .spawn(move || {
            let result = receive_and_exchange(
                listener,
                port,
                &thread_client_id,
                &thread_client_secret,
                &redirect_uri,
                &oauth_state,
                &verifier,
                &nonce,
                &thread_attempt.cancelled,
            );
            if let Ok(mut slot) = thread_attempt.result.lock() {
                *slot = Some(result);
            }
        });

    if spawn_result.is_err() {
        if let Ok(mut attempts) = state.attempts.lock() {
            attempts.remove(&attempt_id);
        }
        return Err("Google sign-in could not start. Please try again.".into());
    }

    Ok(GoogleOAuthStart {
        attempt_id,
        authorization_url,
    })
}

#[tauri::command(rename_all = "camelCase")]
pub fn google_oauth_poll(
    attempt_id: String,
    state: State<'_, GoogleOAuthState>,
) -> Result<GoogleOAuthPoll, String> {
    let attempt = state
        .attempts
        .lock()
        .map_err(|_| "Google sign-in could not be checked. Please try again.".to_string())?
        .get(&attempt_id)
        .cloned();

    let Some(attempt) = attempt else {
        return Ok(GoogleOAuthPoll {
            status: "error",
            id_token: None,
            message: Some("Google sign-in expired. Please try again.".into()),
        });
    };

    let mut result = attempt
        .result
        .lock()
        .map_err(|_| "Google sign-in could not be checked. Please try again.".to_string())?;
    let Some(result) = result.take() else {
        return Ok(GoogleOAuthPoll {
            status: "pending",
            id_token: None,
            message: None,
        });
    };

    if let Ok(mut attempts) = state.attempts.lock() {
        attempts.remove(&attempt_id);
    }

    match result {
        Ok(id_token) => Ok(GoogleOAuthPoll {
            status: "success",
            id_token: Some(id_token),
            message: None,
        }),
        Err(message) if message == "cancelled" => Ok(GoogleOAuthPoll {
            status: "cancelled",
            id_token: None,
            message: None,
        }),
        Err(message) => Ok(GoogleOAuthPoll {
            status: "error",
            id_token: None,
            message: Some(message),
        }),
    }
}

#[tauri::command(rename_all = "camelCase")]
pub fn google_oauth_cancel(
    attempt_id: String,
    state: State<'_, GoogleOAuthState>,
) -> Result<(), String> {
    let attempt = state
        .attempts
        .lock()
        .map_err(|_| "Google sign-in could not be cancelled.".to_string())?
        .remove(&attempt_id);
    if let Some(attempt) = attempt {
        attempt.cancelled.store(true, Ordering::Relaxed);
    }
    Ok(())
}

fn random_token(byte_count: usize) -> Result<String, String> {
    let mut bytes = vec![0u8; byte_count];
    getrandom::getrandom(&mut bytes)
        .map_err(|_| "Google sign-in could not create secure temporary credentials.".to_string())?;
    Ok(URL_SAFE_NO_PAD.encode(bytes))
}

fn build_authorization_url(
    client_id: &str,
    redirect_uri: &str,
    state: &str,
    nonce: &str,
    challenge: &str,
) -> Result<String, String> {
    let mut url = Url::parse(AUTHORIZATION_ENDPOINT)
        .map_err(|_| "Google sign-in could not be prepared.".to_string())?;
    url.query_pairs_mut()
        .append_pair("client_id", client_id)
        .append_pair("redirect_uri", redirect_uri)
        .append_pair("response_type", "code")
        .append_pair("scope", "openid email profile")
        .append_pair("state", state)
        .append_pair("nonce", nonce)
        .append_pair("code_challenge", challenge)
        .append_pair("code_challenge_method", "S256");
    Ok(url.to_string())
}

fn receive_and_exchange(
    listener: TcpListener,
    port: u16,
    client_id: &str,
    client_secret: &str,
    redirect_uri: &str,
    expected_state: &str,
    verifier: &str,
    nonce: &str,
    cancelled: &AtomicBool,
) -> Result<String, String> {
    let expected_host = format!("127.0.0.1:{port}");
    let deadline = Instant::now() + CALLBACK_TIMEOUT;

    loop {
        if cancelled.load(Ordering::Relaxed) {
            return Err("cancelled".into());
        }
        if Instant::now() >= deadline {
            return Err("Google sign-in timed out. Please try again.".into());
        }

        match listener.accept() {
            Ok((mut stream, peer)) => {
                let _ = stream.set_read_timeout(Some(Duration::from_secs(5)));
                let _ = stream.set_write_timeout(Some(Duration::from_secs(5)));
                if !peer.ip().is_loopback() {
                    respond(&mut stream, false);
                    continue;
                }

                let request = match read_request(&mut stream) {
                    Ok(request) => request,
                    Err(()) => {
                        respond(&mut stream, false);
                        continue;
                    }
                };
                match parse_callback_request(&request, &expected_host, expected_state) {
                    Ok(CallbackResult::Code(code)) => {
                        respond(&mut stream, true);
                        return exchange_code(
                            client_id,
                            client_secret,
                            redirect_uri,
                            &code,
                            verifier,
                            nonce,
                        );
                    }
                    Ok(CallbackResult::Denied) => {
                        respond(&mut stream, true);
                        return Err("Google sign-in was cancelled in the browser.".into());
                    }
                    Ok(CallbackResult::Failed(error_code)) => {
                        respond(&mut stream, true);
                        return Err(callback_failure_message(&error_code));
                    }
                    Err(()) => {
                        respond(&mut stream, false);
                    }
                }
            }
            Err(error) if error.kind() == std::io::ErrorKind::WouldBlock => {
                thread::sleep(Duration::from_millis(100));
            }
            Err(_) => return Err("Google sign-in could not receive its local response.".into()),
        }
    }
}

fn read_request(stream: &mut TcpStream) -> Result<String, ()> {
    let mut request = Vec::with_capacity(1024);
    let mut buffer = [0u8; 1024];
    while request.len() < MAX_CALLBACK_REQUEST_BYTES {
        let read = stream.read(&mut buffer).map_err(|_| ())?;
        if read == 0 {
            break;
        }
        request.extend_from_slice(&buffer[..read]);
        if request.windows(4).any(|window| window == b"\r\n\r\n") {
            return String::from_utf8(request).map_err(|_| ());
        }
    }
    Err(())
}

fn parse_callback_request(
    request: &str,
    expected_host: &str,
    expected_state: &str,
) -> Result<CallbackResult, ()> {
    let mut lines = request.split("\r\n");
    let request_line = lines.next().ok_or(())?;
    let mut request_parts = request_line.split_whitespace();
    if request_parts.next() != Some("GET") {
        return Err(());
    }
    let target = request_parts.next().ok_or(())?;
    let version = request_parts.next().ok_or(())?;
    if !matches!(version, "HTTP/1.0" | "HTTP/1.1") || request_parts.next().is_some() {
        return Err(());
    }

    let mut host_header = None;
    for line in lines {
        if line.is_empty() {
            break;
        }
        if let Some((name, value)) = line.split_once(':') {
            if name.eq_ignore_ascii_case("host") {
                if host_header.is_some() {
                    return Err(());
                }
                host_header = Some(value.trim());
            }
        }
    }
    if host_header != Some(expected_host) || !target.starts_with('/') || target.contains('#') {
        return Err(());
    }

    let (path, query) = target.split_once('?').unwrap_or((target, ""));
    if path != "/" || query.is_empty() {
        return Err(());
    }

    let parameters: Vec<(String, String)> = url::form_urlencoded::parse(query.as_bytes())
        .map(|(key, value)| (key.into_owned(), value.into_owned()))
        .collect();
    if parameters.len() > 16 {
        return Err(());
    }

    let state_values: Vec<&str> = parameters
        .iter()
        .filter(|(key, _)| key == "state")
        .map(|(_, value)| value.as_str())
        .collect();
    if state_values.len() != 1 || !constant_time_equal(state_values[0], expected_state) {
        return Err(());
    }

    let codes: Vec<&str> = parameters
        .iter()
        .filter(|(key, _)| key == "code")
        .map(|(_, value)| value.as_str())
        .collect();
    let errors: Vec<&str> = parameters
        .iter()
        .filter(|(key, _)| key == "error")
        .map(|(_, value)| value.as_str())
        .collect();
    if codes.len() > 1 || errors.len() > 1 || (!codes.is_empty() && !errors.is_empty()) {
        return Err(());
    }
    if let Some(error) = errors.first() {
        return match *error {
            "access_denied" => Ok(CallbackResult::Denied),
            "" => Err(()),
            _ => Ok(CallbackResult::Failed((*error).to_owned())),
        };
    }
    let code = codes.first().ok_or(())?;
    if code.is_empty() || code.len() > 4096 {
        return Err(());
    }
    Ok(CallbackResult::Code((*code).to_owned()))
}

fn constant_time_equal(left: &str, right: &str) -> bool {
    let left = left.as_bytes();
    let right = right.as_bytes();
    let mut difference = left.len() ^ right.len();
    for index in 0..left.len().max(right.len()) {
        difference |= usize::from(
            left.get(index).copied().unwrap_or(0) ^ right.get(index).copied().unwrap_or(0),
        );
    }
    difference == 0
}

fn respond(stream: &mut TcpStream, accepted: bool) {
    let (status, title, text) = if accepted {
        (
            "200 OK",
            "Response received",
            "Return to Sectorum while it finishes validating your sign-in.",
        )
    } else {
        (
            "400 Bad Request",
            "Sign-in response rejected",
            "Return to Sectorum and try again.",
        )
    };
    let body = format!(
        "<!doctype html><html lang=\"en\"><meta charset=\"utf-8\"><meta name=\"referrer\" content=\"no-referrer\"><title>{title}</title><body><p>{text}</p></body></html>"
    );
    let response = format!(
        "HTTP/1.1 {status}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {}\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nContent-Security-Policy: default-src 'none'; style-src 'unsafe-inline'\r\nConnection: close\r\n\r\n{body}",
        body.len()
    );
    let _ = stream.write_all(response.as_bytes());
}

fn exchange_code(
    client_id: &str,
    client_secret: &str,
    redirect_uri: &str,
    code: &str,
    verifier: &str,
    expected_nonce: &str,
) -> Result<String, String> {
    let client = reqwest::blocking::Client::builder()
        .timeout(Duration::from_secs(20))
        .build()
        .map_err(|_| "Google sign-in could not reach Google. Please try again.".to_string())?;
    let response = client
        .post(TOKEN_ENDPOINT)
        .form(&token_exchange_fields(
            client_id,
            client_secret,
            code,
            verifier,
            redirect_uri,
        ))
        .send()
        .map_err(|_| "Google could not reach its sign-in service. Please try again.".to_string())?;
    if !response.status().is_success() {
        let error_response = response.json::<GoogleTokenErrorResponse>().ok();
        return Err(token_exchange_failure_message(
            error_response
                .as_ref()
                .and_then(|body| body.error.as_deref()),
            error_response
                .as_ref()
                .and_then(|body| body.error_description.as_deref()),
        ));
    }

    let response = response.json::<GoogleTokenResponse>().map_err(|_| {
        "Google returned an unreadable token response. Please try again.".to_string()
    })?;

    let id_token = response
        .id_token
        .filter(|token| !token.is_empty() && token.len() <= 10_000)
        .ok_or_else(|| {
            "Google's token response did not contain an ID token. Check the requested OpenID scopes."
                .to_string()
        })?;
    validate_id_token_claims(&id_token, client_id, expected_nonce)?;
    Ok(id_token)
}

fn token_exchange_fields<'a>(
    client_id: &'a str,
    client_secret: &'a str,
    code: &'a str,
    verifier: &'a str,
    redirect_uri: &'a str,
) -> [(&'static str, &'a str); 6] {
    [
        ("client_id", client_id),
        ("client_secret", client_secret),
        ("code", code),
        ("code_verifier", verifier),
        ("grant_type", "authorization_code"),
        ("redirect_uri", redirect_uri),
    ]
}

fn callback_failure_message(error_code: &str) -> String {
    match error_code {
        "server_error" | "temporarily_unavailable" => {
            "Google reported a temporary sign-in service error. Please try again.".into()
        }
        "invalid_scope" => {
            "Google rejected the requested sign-in permissions. Check the desktop OAuth configuration.".into()
        }
        _ => format_google_error("Google returned OAuth error", error_code),
    }
}

fn token_exchange_failure_message(error_code: Option<&str>, description: Option<&str>) -> String {
    let message = match error_code {
        Some("invalid_grant") => {
            "Google rejected the authorization code or PKCE verifier. Please start sign-in again."
                .to_owned()
        }
        Some("invalid_client") | Some("unauthorized_client") => {
            "Google rejected the desktop OAuth client configuration.".to_owned()
        }
        Some("invalid_request") => {
            "Google rejected the token request with OAuth error 'invalid_request'.".to_owned()
        }
        Some("redirect_uri_mismatch") => {
            "Google rejected the redirect URI with OAuth error 'redirect_uri_mismatch'. Verify that this is a Desktop app OAuth client.".to_owned()
        }
        Some(error_code) => format_google_error("Google rejected the token exchange", error_code),
        None => "Google rejected the token exchange without a recognized error code. Check the desktop OAuth client configuration.".into(),
    };
    append_google_error_description(message, description)
}

fn append_google_error_description(mut message: String, description: Option<&str>) -> String {
    if let Some(description) = description {
        let safe_description = description
            .chars()
            .filter(|character| !character.is_control())
            .take(180)
            .collect::<String>();
        let safe_description = safe_description.trim();
        if !safe_description.is_empty() {
            message.push_str(" Google details: ");
            message.push_str(safe_description);
        }
    }
    message
}

fn format_google_error(context: &str, error_code: &str) -> String {
    if !error_code.is_empty()
        && error_code.len() <= 64
        && error_code
            .bytes()
            .all(|byte| byte.is_ascii_alphanumeric() || matches!(byte, b'_' | b'-' | b'.'))
    {
        format!("{context} '{error_code}'. Please try again.")
    } else {
        format!("{context} with an unrecognized error code. Please try again.")
    }
}

fn validate_id_token_claims(
    id_token: &str,
    client_id: &str,
    expected_nonce: &str,
) -> Result<(), String> {
    // These unverified claims bind the token to this OAuth attempt. The existing API validates
    // the Google signature and remains the authority for the user's identity.
    let mut parts = id_token.split('.');
    let _header = parts
        .next()
        .ok_or_else(|| invalid_id_token("malformed token structure"))?;
    let payload = parts
        .next()
        .ok_or_else(|| invalid_id_token("malformed token structure"))?;
    let signature = parts
        .next()
        .ok_or_else(|| invalid_id_token("malformed token structure"))?;
    if parts.next().is_some() || signature.is_empty() {
        return Err(invalid_id_token("malformed token structure"));
    }
    let payload_bytes = base64::engine::general_purpose::URL_SAFE_NO_PAD
        .decode(payload)
        .map_err(|_| invalid_id_token("invalid base64url payload"))?;
    let claims: IdTokenClaims = serde_json::from_slice(&payload_bytes)
        .map_err(|_| invalid_id_token("malformed required claims"))?;
    let audience_matches = match &claims.aud {
        serde_json::Value::String(audience) => audience == client_id,
        serde_json::Value::Array(audiences) => {
            audiences.len() == 1 && audiences[0].as_str() == Some(client_id)
        }
        _ => false,
    };
    let now = SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map_err(|_| invalid_id_token("system clock is before the Unix epoch"))?
        .as_secs();
    if !matches!(
        claims.iss.as_str(),
        "https://accounts.google.com" | "accounts.google.com"
    ) {
        return Err(invalid_id_token("unexpected issuer"));
    }
    if !audience_matches {
        return Err(invalid_id_token("unexpected OAuth audience"));
    }
    if claims.exp <= now {
        return Err(expired_id_token_message(claims.exp, now));
    }
    if !constant_time_equal(&claims.nonce, expected_nonce) {
        return Err(invalid_id_token("nonce mismatch"));
    }
    Ok(())
}

fn invalid_id_token(reason: &str) -> String {
    format!("Google ID token validation failed: {reason}. Please try again.")
}

fn expired_id_token_message(exp: u64, now: u64) -> String {
    format!(
        "Google ID token expired {} seconds ago according to this computer's clock. Check its date/time synchronization and retry.",
        now.saturating_sub(exp)
    )
}

#[cfg(test)]
mod tests {
    use super::*;

    const HOST: &str = "127.0.0.1:49152";
    const STATE: &str = "random-state-value";

    fn callback_request(method: &str, target: &str, host: &str) -> String {
        format!("{method} {target} HTTP/1.1\r\nHost: {host}\r\n\r\n")
    }

    #[test]
    fn accepts_only_loopback_root_callback_with_matching_state() {
        let request = callback_request(
            "GET",
            "/?code=authorization-code&state=random-state-value&scope=openid",
            HOST,
        );
        assert!(matches!(
            parse_callback_request(&request, HOST, STATE),
            Ok(CallbackResult::Code(code)) if code == "authorization-code"
        ));
    }

    #[test]
    fn rejects_wrong_state_duplicate_parameters_and_wrong_callback_path() {
        for target in [
            "/?code=code&state=wrong",
            "/?code=code&state=random-state-value&state=random-state-value",
            "/?code=one&code=two&state=random-state-value",
            "/oauth/callback?code=code&state=random-state-value",
        ] {
            let request = callback_request("GET", target, HOST);
            assert!(parse_callback_request(&request, HOST, STATE).is_err());
        }
    }

    #[test]
    fn reports_known_google_token_exchange_failures_by_stage() {
        assert!(
            token_exchange_failure_message(Some("invalid_grant"), None).contains("PKCE verifier")
        );
        assert!(token_exchange_failure_message(Some("invalid_client"), None)
            .contains("client configuration"));
        let redirect_mismatch = token_exchange_failure_message(Some("redirect_uri_mismatch"), None);
        assert!(redirect_mismatch.contains("redirect_uri_mismatch"));
        assert!(redirect_mismatch.contains("Desktop app OAuth client"));
        assert!(
            token_exchange_failure_message(Some("invalid_request"), None)
                .contains("invalid_request")
        );
        assert_eq!(
            token_exchange_failure_message(Some("unexpected"), None),
            "Google rejected the token exchange 'unexpected'. Please try again."
        );
        assert!(
            token_exchange_failure_message(None, None).contains("without a recognized error code")
        );
        assert_eq!(
            token_exchange_failure_message(Some("<html>"), None),
            "Google rejected the token exchange with an unrecognized error code. Please try again."
        );
        assert_eq!(
            token_exchange_failure_message(
                Some("invalid_request"),
                Some("Missing required parameter: redirect_uri\n"),
            ),
            "Google rejected the token request with OAuth error 'invalid_request'. Google details: Missing required parameter: redirect_uri"
        );
    }

    #[test]
    fn token_exchange_sends_client_secret_and_pkce_verifier() {
        let fields = token_exchange_fields(
            "desktop-client-id",
            "desktop-client-secret",
            "one-time-code",
            "one-time-verifier",
            "http://127.0.0.1:49152",
        );
        let values: HashMap<&str, &str> = fields.into_iter().collect();

        assert_eq!(values.get("client_secret"), Some(&"desktop-client-secret"));
        assert_eq!(values.get("code_verifier"), Some(&"one-time-verifier"));
    }

    #[test]
    fn rejects_non_get_wrong_host_and_ambiguous_responses() {
        assert!(parse_callback_request(
            &callback_request("POST", "/?code=code&state=random-state-value", HOST),
            HOST,
            STATE,
        )
        .is_err());
        assert!(parse_callback_request(
            &callback_request("GET", "/?code=code&state=random-state-value", "127.0.0.1:1"),
            HOST,
            STATE,
        )
        .is_err());
        assert!(parse_callback_request(
            &callback_request(
                "GET",
                "/?code=code&error=access_denied&state=random-state-value",
                HOST,
            ),
            HOST,
            STATE,
        )
        .is_err());
    }

    #[test]
    fn maps_google_consent_denial_only_after_state_validation() {
        let request = callback_request(
            "GET",
            "/?error=access_denied&state=random-state-value",
            HOST,
        );
        assert!(matches!(
            parse_callback_request(&request, HOST, STATE),
            Ok(CallbackResult::Denied)
        ));

        let request =
            callback_request("GET", "/?error=server_error&state=random-state-value", HOST);
        assert!(matches!(
            parse_callback_request(&request, HOST, STATE),
            Ok(CallbackResult::Failed(error)) if error == "server_error"
        ));
        assert!(
            callback_failure_message("server_error").contains("temporary sign-in service error")
        );
        assert_eq!(
            callback_failure_message("custom_oauth_error"),
            "Google returned OAuth error 'custom_oauth_error'. Please try again."
        );
    }

    #[test]
    fn authorization_url_contains_code_flow_pkce_state_and_nonce() {
        let verifier = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_";
        let challenge = URL_SAFE_NO_PAD.encode(Sha256::digest(verifier.as_bytes()));
        let url = Url::parse(
            &build_authorization_url(
                "desktop.apps.googleusercontent.com",
                "http://127.0.0.1:49152",
                "one-time-state",
                "one-time-nonce",
                &challenge,
            )
            .unwrap(),
        )
        .unwrap();
        let parameters: HashMap<String, String> = url.query_pairs().into_owned().collect();

        assert_eq!(url.as_str().split('?').next(), Some(AUTHORIZATION_ENDPOINT));
        assert_eq!(
            parameters.get("response_type").map(String::as_str),
            Some("code")
        );
        assert_eq!(
            parameters.get("code_challenge_method").map(String::as_str),
            Some("S256")
        );
        assert_eq!(
            parameters.get("code_challenge").map(String::as_str),
            Some(challenge.as_str())
        );
        assert_eq!(
            parameters.get("state").map(String::as_str),
            Some("one-time-state")
        );
        assert_eq!(
            parameters.get("nonce").map(String::as_str),
            Some("one-time-nonce")
        );
        assert_eq!(
            parameters.get("redirect_uri").map(String::as_str),
            Some("http://127.0.0.1:49152")
        );
    }

    #[test]
    fn accepts_only_unexpired_id_token_claims_for_expected_client_and_nonce() {
        let token = test_id_token(
            "https://accounts.google.com",
            "desktop.apps.googleusercontent.com",
            u64::MAX,
            "expected-nonce",
        );
        assert!(validate_id_token_claims(
            &token,
            "desktop.apps.googleusercontent.com",
            "expected-nonce",
        )
        .is_ok());

        let invalid_tokens = [
            (
                test_id_token(
                    "https://attacker.example",
                    "desktop.apps.googleusercontent.com",
                    u64::MAX,
                    "expected-nonce",
                ),
                "unexpected issuer",
            ),
            (
                test_id_token(
                    "https://accounts.google.com",
                    "other.apps.googleusercontent.com",
                    u64::MAX,
                    "expected-nonce",
                ),
                "unexpected OAuth audience",
            ),
            (
                test_id_token(
                    "https://accounts.google.com",
                    "desktop.apps.googleusercontent.com",
                    1,
                    "expected-nonce",
                ),
                "expired token",
            ),
            (
                test_id_token(
                    "https://accounts.google.com",
                    "desktop.apps.googleusercontent.com",
                    u64::MAX,
                    "other-nonce",
                ),
                "nonce mismatch",
            ),
        ];
        for (invalid_token, reason) in invalid_tokens {
            assert_eq!(
                validate_id_token_claims(
                    &invalid_token,
                    "desktop.apps.googleusercontent.com",
                    "expected-nonce",
                )
                .unwrap_err(),
                format!("Google ID token validation failed: {reason}. Please try again.")
            );
        }
        assert!(validate_id_token_claims(
            "malformed",
            "desktop.apps.googleusercontent.com",
            "expected-nonce",
        )
        .unwrap_err()
        .contains("malformed token structure"));
        assert_eq!(
            expired_id_token_message(100, 150),
            "Google ID token expired 50 seconds ago according to this computer's clock. Check its date/time synchronization and retry."
        );
    }

    fn test_id_token(issuer: &str, audience: &str, expires_at: u64, nonce: &str) -> String {
        let header = URL_SAFE_NO_PAD.encode(br#"{"alg":"RS256"}"#);
        let payload = URL_SAFE_NO_PAD.encode(
            serde_json::to_vec(&serde_json::json!({
                "iss": issuer,
                "aud": audience,
                "exp": expires_at,
                "nonce": nonce,
            }))
            .unwrap(),
        );
        format!("{header}.{payload}.test-signature")
    }
}

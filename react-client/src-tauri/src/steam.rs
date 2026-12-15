use serde::Serialize;
use std::sync::{
    atomic::{AtomicBool, Ordering},
    Arc, Mutex,
};
use std::thread::{self, JoinHandle};
use std::time::Duration;
use steamworks::Client;
use tauri::State;

#[derive(Clone, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct SteamStatus {
    enabled: bool,
    initialized: bool,
    logged_on: bool,
    app_id: Option<u32>,
    steam_id64: Option<String>,
    persona_name: Option<String>,
    issue: Option<String>,
}

struct SteamRuntime {
    client: Option<Client>,
    configured_app_id: Option<u32>,
    issue: Option<String>,
}

pub struct SteamBridge {
    runtime: Arc<Mutex<SteamRuntime>>,
    stop_callbacks: Arc<AtomicBool>,
    callback_thread: Mutex<Option<JoinHandle<()>>>,
    shutdown_started: AtomicBool,
}

impl SteamBridge {
    pub fn initialize() -> Self {
        let (client, configured_app_id, issue) = match parse_app_id(option_env!("SECTORUM_STEAM_APP_ID")) {
            Ok(app_id) => match Client::init_app(app_id) {
                Ok(client) => (Some(client), Some(app_id), None),
                Err(_) => (
                    None,
                    Some(app_id),
                    Some("Steam initialization failed. Confirm Steam is running, this Windows user owns the configured App ID, and the Steam runtime DLL is beside the executable.".to_string()),
                ),
            },
            Err(issue) => (None, None, Some(issue)),
        };

        let runtime = Arc::new(Mutex::new(SteamRuntime {
            client,
            configured_app_id,
            issue,
        }));
        let stop_callbacks = Arc::new(AtomicBool::new(false));
        let callback_thread = if runtime
            .lock()
            .expect("Steam runtime mutex poisoned during initialization")
            .client
            .is_some()
        {
            let callback_runtime = Arc::clone(&runtime);
            let callback_stop = Arc::clone(&stop_callbacks);
            match thread::Builder::new()
                .name("sectorum-steam-callbacks".into())
                .spawn(move || {
                    while !callback_stop.load(Ordering::Acquire) {
                        if let Ok(runtime) = callback_runtime.lock() {
                            if let Some(client) = runtime.client.as_ref() {
                                client.run_callbacks();
                            }
                        }
                        thread::sleep(Duration::from_millis(10));
                    }
                }) {
                Ok(handle) => Some(handle),
                Err(_) => {
                    if let Ok(mut runtime) = runtime.lock() {
                        runtime.client.take();
                        runtime.issue = Some(
                            "Steam initialized, but its callback worker could not start.".into(),
                        );
                    }
                    None
                }
            }
        } else {
            None
        };

        Self {
            runtime,
            stop_callbacks,
            callback_thread: Mutex::new(callback_thread),
            shutdown_started: AtomicBool::new(false),
        }
    }

    pub fn shutdown(&self) {
        if self.shutdown_started.swap(true, Ordering::AcqRel) {
            return;
        }

        self.stop_callbacks.store(true, Ordering::Release);
        if let Ok(mut callback_thread) = self.callback_thread.lock() {
            if let Some(handle) = callback_thread.take() {
                let _ = handle.join();
            }
        }

        // Dropping the final steamworks::Client releases the Steam API once.
        if let Ok(mut runtime) = self.runtime.lock() {
            runtime.client.take();
        }
    }

    fn status(&self) -> SteamStatus {
        let Ok(runtime) = self.runtime.lock() else {
            return unavailable_status(
                None,
                Some("Steam status is temporarily unavailable.".into()),
            );
        };

        let Some(client) = runtime.client.as_ref() else {
            return unavailable_status(runtime.configured_app_id, runtime.issue.clone());
        };

        let user = client.user();
        let steam_id = user.steam_id();
        SteamStatus {
            enabled: true,
            initialized: true,
            logged_on: user.logged_on(),
            app_id: Some(client.utils().app_id().0),
            steam_id64: Some(steam_id.raw().to_string()),
            persona_name: Some(client.friends().name()),
            issue: None,
        }
    }
}

impl Drop for SteamBridge {
    fn drop(&mut self) {
        self.shutdown();
    }
}

#[tauri::command]
pub fn steam_status(steam: State<'_, SteamBridge>) -> SteamStatus {
    steam.status()
}

fn parse_app_id(raw: Option<&str>) -> Result<u32, String> {
    let Some(raw) = raw else {
        return Err("Steam App ID is not configured for this build.".into());
    };
    let app_id = raw
        .parse::<u32>()
        .map_err(|_| "Steam App ID must be a positive decimal integer.".to_string())?;
    if app_id == 0 {
        return Err("Steam App ID must be a positive decimal integer.".into());
    }
    Ok(app_id)
}

fn unavailable_status(app_id: Option<u32>, issue: Option<String>) -> SteamStatus {
    SteamStatus {
        enabled: true,
        initialized: false,
        logged_on: false,
        app_id,
        steam_id64: None,
        persona_name: None,
        issue,
    }
}

#[cfg(test)]
mod tests {
    use super::parse_app_id;

    #[test]
    fn app_id_must_be_a_positive_decimal_integer() {
        assert_eq!(parse_app_id(Some("480")).unwrap(), 480);
        assert!(parse_app_id(None).is_err());
        assert!(parse_app_id(Some("0")).is_err());
        assert!(parse_app_id(Some("not-an-id")).is_err());
    }
}

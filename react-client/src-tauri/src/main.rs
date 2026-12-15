#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

mod google_oauth;
#[cfg(feature = "steam")]
mod steam;

fn main() {
    let builder = tauri::Builder::default()
        .manage(google_oauth::GoogleOAuthState::default())
        .plugin(tauri_plugin_opener::init());

    #[cfg(feature = "steam")]
    let builder = builder
        .manage(steam::SteamBridge::initialize())
        .invoke_handler(tauri::generate_handler![
            google_oauth::google_oauth_start,
            google_oauth::google_oauth_poll,
            google_oauth::google_oauth_cancel,
            steam::steam_status,
        ]);

    #[cfg(not(feature = "steam"))]
    let builder = builder.invoke_handler(tauri::generate_handler![
        google_oauth::google_oauth_start,
        google_oauth::google_oauth_poll,
        google_oauth::google_oauth_cancel,
    ]);

    let app = builder
        .build(tauri::generate_context!())
        .expect("failed to build Sectorum desktop client");

    app.run(|_app_handle, event| {
        #[cfg(feature = "steam")]
        if let tauri::RunEvent::Exit = event {
            _app_handle.state::<steam::SteamBridge>().shutdown();
        }
    });
}

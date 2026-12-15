fn main() {
    println!("cargo:rerun-if-env-changed=SECTORUM_STEAM_APP_ID");
    tauri_build::build()
}

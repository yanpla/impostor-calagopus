use serde::{Deserialize, Serialize};
use utoipa::ToSchema;

/// Mirrors the `/v1/state` response of the `Impostor.Plugins.CalagopusAdmin` plugin.
///
/// These types are re-serialized verbatim to the frontend, so the wire format the plugin emits is
/// the wire format the panel's API exposes. Keeping them in one struct means the frontend only
/// polls a single endpoint for the whole page.
#[derive(ToSchema, Serialize, Deserialize, Clone, Debug)]
pub struct State {
    pub server: ServerInfo,
    pub totals: Totals,
    pub games: Vec<Game>,
    pub clients: Vec<Client>,
    pub bans: Vec<Ban>,
}

#[derive(ToSchema, Serialize, Deserialize, Clone, Debug)]
pub struct ServerInfo {
    pub uptime_seconds: i64,
    pub started_at: String,
    pub runtime: String,
    pub os: String,
    pub pid: i32,
    pub plugin_version: String,
}

#[derive(ToSchema, Serialize, Deserialize, Clone, Debug)]
pub struct Totals {
    pub games: i64,
    pub players: i64,
    pub public_games: i64,
    pub active_games: i64,
    pub banned_ips: i64,
}

#[derive(ToSchema, Serialize, Deserialize, Clone, Debug)]
pub struct Game {
    pub code: String,
    pub display_name: Option<String>,
    pub state: String,
    pub is_public: bool,
    pub player_count: i64,
    pub max_players: i64,
    pub impostor_count: i64,
    pub map: String,
    pub game_mode: String,
    pub host_client_id: Option<i64>,
    pub host_name: Option<String>,
    pub players: Vec<GamePlayer>,
}

#[derive(ToSchema, Serialize, Deserialize, Clone, Debug)]
pub struct GamePlayer {
    pub client_id: i64,
    pub name: String,
    pub is_host: bool,
    pub is_impostor: bool,
    pub is_dead: bool,
    pub ip: Option<String>,
    pub ping: Option<i64>,
}

#[derive(ToSchema, Serialize, Deserialize, Clone, Debug)]
pub struct Client {
    pub client_id: i64,
    pub name: String,
    pub ip: Option<String>,
    pub ping: Option<i64>,
    pub game_code: Option<String>,
    pub platform: String,
    pub game_version: String,
    pub language: String,
    pub is_connected: bool,
}

#[derive(ToSchema, Serialize, Deserialize, Clone, Debug)]
pub struct Ban {
    pub ip: String,
    pub reason: Option<String>,
    pub created_at: String,
}

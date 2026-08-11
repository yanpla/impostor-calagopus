use axum::http::StatusCode;
use serde::Deserialize;
use shared::{State, models::server::Server, response::DisplayError};
use std::{
    collections::HashMap,
    sync::LazyLock,
    time::{Duration, Instant},
};
use tokio::io::{AsyncReadExt, AsyncWriteExt};

pub mod types;

/// Path, relative to the server's root, of the handshake file the plugin writes on startup.
const HANDSHAKE_PATH: &str = "calagopus/admin.json";

/// The handshake file is tiny; refuse anything that isn't, rather than buffering a large file
/// somebody dropped at that path.
const HANDSHAKE_MAX_BYTES: u64 = 8 * 1024;

/// Cap on the admin API response we'll buffer. The state payload grows with player count, but a
/// megabyte is far beyond any realistic lobby.
const MAX_RESPONSE_BYTES: u64 = 4 * 1024 * 1024;

/// How long a resolved port/token pair stays usable before we re-read the handshake file.
const HANDSHAKE_TTL: Duration = Duration::from_secs(300);

/// A whole request is a WebSocket upgrade plus a round trip through the node; if the game server is
/// wedged we want to fail the panel request rather than hang the HTTP worker.
const REQUEST_TIMEOUT: Duration = Duration::from_secs(15);

#[derive(Clone, Debug, Deserialize)]
struct Handshake {
    port: u16,
    token: String,
}

struct CachedHandshake {
    handshake: Handshake,
    fetched_at: Instant,
}

/// Cache keyed by server UUID, so a page poll doesn't re-read the handshake file every few seconds.
static HANDSHAKE_CACHE: LazyLock<tokio::sync::RwLock<HashMap<uuid::Uuid, CachedHandshake>>> =
    LazyLock::new(|| tokio::sync::RwLock::new(HashMap::new()));

/// Drops a server's cached handshake, forcing the next request to re-read the file.
async fn invalidate(server_uuid: uuid::Uuid) {
    HANDSHAKE_CACHE.write().await.remove(&server_uuid);
}

fn not_installed() -> anyhow::Error {
    DisplayError::new(
        "Could not read calagopus/admin.json on this server. Install the Calagopus Admin plugin \
         into Impostor's plugins folder and start the server at least once.",
    )
    .with_status(StatusCode::NOT_FOUND)
    .into()
}

fn offline() -> anyhow::Error {
    DisplayError::new("Could not reach the Impostor admin API. Is the server running?")
        .with_status(StatusCode::CONFLICT)
        .into()
}

async fn wings_client(
    state: &State,
    server: &Server,
) -> Result<wings_api::client::WingsClient, anyhow::Error> {
    server
        .node
        .fetch_cached(&state.database)
        .await?
        .api_client(&state.database)
        .await
}

/// Reads (or returns the cached) port and token the plugin published for this server.
async fn handshake(state: &State, server: &Server) -> Result<Handshake, anyhow::Error> {
    if let Some(cached) = HANDSHAKE_CACHE.read().await.get(&server.uuid)
        && cached.fetched_at.elapsed() < HANDSHAKE_TTL
    {
        return Ok(cached.handshake.clone());
    }

    let client = wings_client(state, server).await?;

    let mut reader = client
        .get_servers_server_files_contents(
            server.uuid,
            &wings_api::servers_server_files_contents::get::Query {
                file: Some(HANDSHAKE_PATH.into()),
                download: Some(false),
                max_size: Some(HANDSHAKE_MAX_BYTES),
                ..Default::default()
            },
        )
        .await
        .map_err(|_| not_installed())?;

    let mut contents = String::new();
    reader
        .read_to_string(&mut contents)
        .await
        .map_err(|_| not_installed())?;

    let handshake: Handshake = serde_json::from_str(&contents).map_err(|_| {
        DisplayError::new(
            "calagopus/admin.json is not valid JSON; delete it and restart the server.",
        )
        .with_status(StatusCode::CONFLICT)
    })?;

    HANDSHAKE_CACHE.write().await.insert(
        server.uuid,
        CachedHandshake {
            handshake: handshake.clone(),
            fetched_at: Instant::now(),
        },
    );

    Ok(handshake)
}

/// Performs one request against the plugin's admin API.
///
/// The plugin listens on an *unpublished* container port, so the only way in is a Wings query
/// tunnel: Wings opens the socket from the node's side and proxies the bytes back over a WebSocket.
/// That gives us an ordinary `AsyncRead + AsyncWrite`, which we speak plain HTTP/1.1 over.
async fn request_raw(
    state: &State,
    server: &Server,
    method: &str,
    path: &str,
    body: Option<serde_json::Value>,
) -> Result<(u16, String), anyhow::Error> {
    let handshake = handshake(state, server).await?;
    let client = wings_client(state, server).await?;

    let mut tunnel = client
        .open_tunnel_tcp(server.uuid, handshake.port)
        .await
        .map_err(|_| offline())?;

    let body = body.map(|value| value.to_string()).unwrap_or_default();

    // `Connection: close` lets us read the response body to EOF instead of tracking Content-Length.
    let request = format!(
        "{method} {path} HTTP/1.1\r\n\
         Host: localhost\r\n\
         Authorization: Bearer {token}\r\n\
         Content-Type: application/json\r\n\
         Content-Length: {length}\r\n\
         Connection: close\r\n\
         \r\n\
         {body}",
        token = handshake.token,
        length = body.len(),
    );

    tunnel.write_all(request.as_bytes()).await?;
    tunnel.flush().await?;

    let mut response = Vec::new();
    tokio::io::AsyncReadExt::take(&mut tunnel, MAX_RESPONSE_BYTES)
        .read_to_end(&mut response)
        .await?;

    parse_response(&response)
}

/// Splits an HTTP/1.1 response into its status code and body.
fn parse_response(response: &[u8]) -> Result<(u16, String), anyhow::Error> {
    // Wings accepts the tunnel upgrade before it knows whether the container port is listening; a
    // refused connection shows up here as a cleanly-closed stream with nothing in it. Calling that
    // "malformed" would be misleading, so name the likely cause instead.
    if response.is_empty() {
        return Err(DisplayError::new(
            "The server is running but nothing is listening on the admin API port. Check that the \
             Calagopus Admin plugin loaded successfully in the server's console log.",
        )
        .with_status(StatusCode::CONFLICT)
        .into());
    }

    let separator = response
        .windows(4)
        .position(|window| window == b"\r\n\r\n")
        .ok_or_else(|| {
            anyhow::Error::from(
                DisplayError::new("The Impostor admin API returned a malformed response.")
                    .with_status(StatusCode::BAD_GATEWAY),
            )
        })?;

    let head = String::from_utf8_lossy(&response[..separator]);
    let body = String::from_utf8_lossy(&response[separator + 4..]).into_owned();

    let status = head
        .lines()
        .next()
        .and_then(|line| line.split_whitespace().nth(1))
        .and_then(|code| code.parse::<u16>().ok())
        .ok_or_else(|| {
            anyhow::Error::from(
                DisplayError::new("The Impostor admin API returned a malformed status line.")
                    .with_status(StatusCode::BAD_GATEWAY),
            )
        })?;

    Ok((status, body))
}

/// Performs a request and maps a non-2xx response onto a panel error.
async fn request(
    state: &State,
    server: &Server,
    method: &str,
    path: &str,
    body: Option<serde_json::Value>,
) -> Result<String, anyhow::Error> {
    let (status, body) = tokio::time::timeout(
        REQUEST_TIMEOUT,
        request_raw(state, server, method, path, body),
    )
    .await
    .map_err(|_| {
        anyhow::Error::from(
            DisplayError::new("The Impostor admin API did not respond in time.")
                .with_status(StatusCode::GATEWAY_TIMEOUT),
        )
    })??;

    if (200..300).contains(&status) {
        return Ok(body);
    }

    // A rotated token (the operator deleted admin.json, or the server was reinstalled) shows up as
    // a 401 against a cached secret. Drop the cache so the next attempt picks up the new one.
    if status == 401 {
        invalidate(server.uuid).await;
    }

    #[derive(Deserialize)]
    struct ErrorBody {
        error: String,
    }

    let message = serde_json::from_str::<ErrorBody>(&body)
        .map(|parsed| parsed.error)
        .unwrap_or_else(|_| format!("The Impostor admin API returned HTTP {status}."));

    Err(DisplayError::new(message)
        .with_status(StatusCode::from_u16(status).unwrap_or(StatusCode::BAD_GATEWAY))
        .into())
}

pub async fn get_state(state: &State, server: &Server) -> Result<types::State, anyhow::Error> {
    let body = request(state, server, "GET", "/v1/state", None).await?;

    serde_json::from_str(&body).map_err(|err| {
        DisplayError::new(format!(
            "Could not parse the Impostor admin API response: {err}. Is the plugin up to date?"
        ))
        .with_status(StatusCode::BAD_GATEWAY)
        .into()
    })
}

pub async fn post(
    state: &State,
    server: &Server,
    path: &str,
    body: serde_json::Value,
) -> Result<(), anyhow::Error> {
    request(state, server, "POST", path, Some(body)).await?;
    Ok(())
}

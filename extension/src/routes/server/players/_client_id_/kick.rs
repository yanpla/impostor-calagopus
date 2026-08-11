use shared::State;
use utoipa_axum::{router::OpenApiRouter, routes};

mod post {
    use axum::extract::Path;
    use serde::{Deserialize, Serialize};
    use shared::{
        ApiError, GetState,
        models::{
            server::{GetServer, GetServerActivityLogger},
            user::GetPermissionManager,
        },
        response::{ApiResponse, ApiResponseResult},
    };
    use utoipa::ToSchema;

    #[derive(ToSchema, Deserialize)]
    pub struct Payload {
        /// Shown to the kicked player. Defaults to a generic notice.
        #[schema(max_length = 255)]
        reason: Option<String>,
    }

    #[derive(ToSchema, Serialize)]
    struct Response {}

    #[utoipa::path(post, path = "/", responses(
        (status = OK, body = inline(Response)),
        (status = NOT_FOUND, body = ApiError, description = "no connected client with that id"),
    ), request_body = inline(Payload), params(
        ("server" = uuid::Uuid, description = "The server ID"),
        ("client_id" = i64, description = "The Impostor client ID", example = 3),
    ))]
    pub async fn route(
        state: GetState,
        permissions: GetPermissionManager,
        server: GetServer,
        activity: GetServerActivityLogger,
        Path((_server, client_id)): Path<(uuid::Uuid, i64)>,
        shared::Payload(data): shared::Payload<Payload>,
    ) -> ApiResponseResult {
        permissions.has_server_permission("impostor.kick")?;

        crate::impostor::post(
            &state,
            &server,
            "/v1/player/kick",
            serde_json::json!({ "client_id": client_id, "reason": data.reason }),
        )
        .await?;

        activity
            .log(
                "server:impostor.player-kick",
                serde_json::json!({ "client_id": client_id, "reason": data.reason }),
            )
            .await;

        ApiResponse::new_serialized(Response {}).ok()
    }
}

pub fn router(state: &State) -> OpenApiRouter<State> {
    OpenApiRouter::new()
        .routes(routes!(post::route))
        .with_state(state.clone())
}

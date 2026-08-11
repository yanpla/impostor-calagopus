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

    #[derive(ToSchema, Deserialize, Default)]
    pub struct Payload {
        /// Shown to the disconnected players. Defaults to a generic notice.
        #[schema(max_length = 255)]
        reason: Option<String>,
    }

    #[derive(ToSchema, Serialize)]
    struct Response {}

    #[utoipa::path(post, path = "/", responses(
        (status = OK, body = inline(Response)),
        (status = NOT_FOUND, body = ApiError, description = "no lobby with that code"),
    ), request_body = inline(Payload), params(
        ("server" = uuid::Uuid, description = "The server ID"),
        ("code" = String, description = "The lobby code", example = "ABCDEF"),
    ))]
    pub async fn route(
        state: GetState,
        permissions: GetPermissionManager,
        server: GetServer,
        activity: GetServerActivityLogger,
        Path((_server, code)): Path<(uuid::Uuid, String)>,
        shared::Payload(data): shared::Payload<Payload>,
    ) -> ApiResponseResult {
        permissions.has_server_permission("impostor.manage-games")?;

        crate::impostor::post(
            &state,
            &server,
            "/v1/game/close",
            serde_json::json!({ "game_code": code, "reason": data.reason }),
        )
        .await?;

        activity
            .log(
                "server:impostor.game-close",
                serde_json::json!({ "game_code": code, "reason": data.reason }),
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

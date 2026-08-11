use shared::State;
use utoipa_axum::{router::OpenApiRouter, routes};

mod put {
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
        is_public: bool,
    }

    #[derive(ToSchema, Serialize)]
    struct Response {}

    #[utoipa::path(put, path = "/", responses(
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
            "/v1/game/privacy",
            serde_json::json!({ "game_code": code, "is_public": data.is_public }),
        )
        .await?;

        activity
            .log(
                "server:impostor.game-privacy",
                serde_json::json!({ "game_code": code, "is_public": data.is_public }),
            )
            .await;

        ApiResponse::new_serialized(Response {}).ok()
    }
}

pub fn router(state: &State) -> OpenApiRouter<State> {
    OpenApiRouter::new()
        .routes(routes!(put::route))
        .with_state(state.clone())
}

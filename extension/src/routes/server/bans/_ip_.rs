use shared::State;
use utoipa_axum::{router::OpenApiRouter, routes};

mod delete {
    use axum::extract::Path;
    use serde::Serialize;
    use shared::{
        ApiError, GetState,
        models::{
            server::{GetServer, GetServerActivityLogger},
            user::GetPermissionManager,
        },
        response::{ApiResponse, ApiResponseResult},
    };
    use utoipa::ToSchema;

    #[derive(ToSchema, Serialize)]
    struct Response {}

    #[utoipa::path(delete, path = "/", responses(
        (status = OK, body = inline(Response)),
        (status = NOT_FOUND, body = ApiError),
    ), params(
        ("server" = uuid::Uuid, description = "The server ID"),
        ("ip" = String, description = "The banned IP address", example = "203.0.113.7"),
    ))]
    pub async fn route(
        state: GetState,
        permissions: GetPermissionManager,
        server: GetServer,
        activity: GetServerActivityLogger,
        Path((_server, ip)): Path<(uuid::Uuid, String)>,
    ) -> ApiResponseResult {
        permissions.has_server_permission("impostor.ban")?;

        crate::impostor::post(
            &state,
            &server,
            "/v1/unban/ip",
            serde_json::json!({ "ip": ip }),
        )
        .await?;

        activity
            .log("server:impostor.unban-ip", serde_json::json!({ "ip": ip }))
            .await;

        ApiResponse::new_serialized(Response {}).ok()
    }
}

pub fn router(state: &State) -> OpenApiRouter<State> {
    OpenApiRouter::new()
        .routes(routes!(delete::route))
        .with_state(state.clone())
}

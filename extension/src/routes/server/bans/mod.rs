use shared::State;
use utoipa_axum::{router::OpenApiRouter, routes};

mod _ip_;

mod post {
    use axum::http::StatusCode;
    use garde::Validate;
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

    #[derive(ToSchema, Validate, Deserialize)]
    pub struct Payload {
        #[garde(ip)]
        #[schema(example = "203.0.113.7")]
        ip: String,

        #[garde(length(chars, max = 255))]
        #[schema(max_length = 255)]
        reason: Option<String>,
    }

    #[derive(ToSchema, Serialize)]
    struct Response {}

    /// Bans an IP address server-wide and disconnects anyone currently connected from it.
    #[utoipa::path(post, path = "/", responses(
        (status = OK, body = inline(Response)),
        (status = BAD_REQUEST, body = ApiError),
    ), request_body = inline(Payload), params(
        ("server" = uuid::Uuid, description = "The server ID"),
    ))]
    pub async fn route(
        state: GetState,
        permissions: GetPermissionManager,
        server: GetServer,
        activity: GetServerActivityLogger,
        shared::Payload(data): shared::Payload<Payload>,
    ) -> ApiResponseResult {
        if let Err(errors) = shared::utils::validate_data(&data) {
            return ApiResponse::new_serialized(ApiError::new_strings_value(errors))
                .with_status(StatusCode::BAD_REQUEST)
                .ok();
        }

        permissions.has_server_permission("impostor.ban")?;

        crate::impostor::post(
            &state,
            &server,
            "/v1/ban/ip",
            serde_json::json!({ "ip": data.ip, "reason": data.reason }),
        )
        .await?;

        activity
            .log(
                "server:impostor.ban-ip",
                serde_json::json!({ "ip": data.ip, "reason": data.reason }),
            )
            .await;

        ApiResponse::new_serialized(Response {}).ok()
    }
}

pub fn router(state: &State) -> OpenApiRouter<State> {
    OpenApiRouter::new()
        .routes(routes!(post::route))
        .nest("/{ip}", _ip_::router(state))
        .with_state(state.clone())
}

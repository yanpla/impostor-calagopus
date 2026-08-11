use shared::State;
use utoipa_axum::router::OpenApiRouter;

mod _client_id_;

pub fn router(state: &State) -> OpenApiRouter<State> {
    OpenApiRouter::new()
        .nest("/{client_id}", _client_id_::router(state))
        .with_state(state.clone())
}

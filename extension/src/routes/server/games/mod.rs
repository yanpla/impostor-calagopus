use shared::State;
use utoipa_axum::router::OpenApiRouter;

mod _code_;

pub fn router(state: &State) -> OpenApiRouter<State> {
    OpenApiRouter::new()
        .nest("/{code}", _code_::router(state))
        .with_state(state.clone())
}

use shared::State;
use utoipa_axum::router::OpenApiRouter;

mod ban;
mod kick;

pub fn router(state: &State) -> OpenApiRouter<State> {
    OpenApiRouter::new()
        .nest("/kick", kick::router(state))
        .nest("/ban", ban::router(state))
        .with_state(state.clone())
}

use shared::State;
use utoipa_axum::router::OpenApiRouter;

mod close;
mod message;
mod privacy;

pub fn router(state: &State) -> OpenApiRouter<State> {
    OpenApiRouter::new()
        .nest("/message", message::router(state))
        .nest("/close", close::router(state))
        .nest("/privacy", privacy::router(state))
        .with_state(state.clone())
}

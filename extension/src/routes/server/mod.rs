use shared::State;
use utoipa_axum::router::OpenApiRouter;

mod bans;
mod broadcast;
mod games;
mod players;
mod state;

pub fn router(state: &State) -> OpenApiRouter<State> {
    OpenApiRouter::new()
        .nest("/state", state::router(state))
        .nest("/broadcast", broadcast::router(state))
        .nest("/games", games::router(state))
        .nest("/players", players::router(state))
        .nest("/bans", bans::router(state))
        .with_state(state.clone())
}

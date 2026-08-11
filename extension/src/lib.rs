use indexmap::IndexMap;
use shared::{
    State,
    extensions::{Extension, ExtensionPermissionsBuilder, ExtensionRouteBuilder},
    permissions::PermissionGroup,
};

pub mod impostor;
mod routes;

#[derive(Default)]
pub struct ExtensionStruct;

#[async_trait::async_trait]
impl Extension for ExtensionStruct {
    async fn initialize(&mut self, _state: State) {
        tracing::info!("impostor admin extension loaded");
    }

    async fn initialize_router(
        &mut self,
        state: State,
        builder: ExtensionRouteBuilder,
    ) -> ExtensionRouteBuilder {
        builder.add_client_server_api_router(|routes| {
            routes.nest("/impostor", routes::server::router(&state))
        })
    }

    async fn initialize_permissions(
        &mut self,
        _state: State,
        builder: ExtensionPermissionsBuilder,
    ) -> ExtensionPermissionsBuilder {
        builder.add_server_permission_group(
            "impostor",
            PermissionGroup {
                description: "Permissions for administrating an Impostor (Among Us) game server.",
                permissions: IndexMap::from([
                    (
                        "read",
                        "Allows viewing live lobbies, connected players and the ban list.",
                    ),
                    (
                        "broadcast",
                        "Allows sending chat messages to lobbies on this server.",
                    ),
                    ("kick", "Allows disconnecting players from this server."),
                    (
                        "ban",
                        "Allows banning and unbanning IP addresses on this server.",
                    ),
                    (
                        "manage-games",
                        "Allows closing lobbies and switching them between public and private.",
                    ),
                ]),
            },
        )
    }
}

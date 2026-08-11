import { faUserSecret } from '@fortawesome/free-solid-svg-icons';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { Extension, type ExtensionContext } from 'shared';
import ImpostorPage from './ImpostorPage.tsx';
import { getExtTranslations } from './translations.ts';

/**
 * The Impostor tab is registered for every server. Restricting it to Impostor eggs is the job of
 * the Panel's Egg Configuration route order (Admin -> Egg Configurations), which is the supported
 * mechanism for per-egg route visibility - a `filter` here cannot read the server store, since that
 * store is context-scoped and `filter` is invoked during render rather than from a component.
 *
 * On a non-Impostor server the page simply reports that the admin plugin isn't installed.
 */
class ImpostorExtension extends Extension {
  public cardConfigurationPage: React.FC | null = null;
  public cardComponent: React.FC | null = null;
  public cardIcon: React.ReactNode = <FontAwesomeIcon icon={faUserSecret} />;

  public initialize(ctx: ExtensionContext): void {
    ctx.extensionRegistry.permissionIcons.addServerPermissionIcon('impostor', <FontAwesomeIcon icon={faUserSecret} />);

    ctx.extensionRegistry.enterRoutes((routes) =>
      routes.addServerRoute({
        name: () => getExtTranslations().t('title', {}),
        icon: faUserSecret,
        path: '/impostor',
        element: ImpostorPage,
        permission: 'impostor.read',
      }),
    );
  }
}

export default new ImpostorExtension();

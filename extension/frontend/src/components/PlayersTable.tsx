import { faBan, faUserSlash } from '@fortawesome/free-solid-svg-icons';
import { useState } from 'react';
import { httpErrorToHuman } from '@/api/axios.ts';
import ContextMenu from '@/elements/ContextMenu.tsx';
import TextInput from '@/elements/input/TextInput.tsx';
import ConfirmationModal from '@/elements/modals/ConfirmationModal.tsx';
import Table, { NoItems, TableData, TableRow } from '@/elements/Table.tsx';
import { useServerCan } from '@/plugins/usePermissions.ts';
import { useToast } from '@/providers/ToastProvider.tsx';
import banPlayer from '../api/banPlayer.ts';
import kickPlayer from '../api/kickPlayer.ts';
import type { ImpostorClient } from '../lib/schemas.ts';
import { useExtTranslations } from '../translations.ts';

interface Props {
  serverUuid: string;
  clients: ImpostorClient[];
  onChanged: () => void;
}

export default function PlayersTable({ serverUuid, clients, onChanged }: Props) {
  const { t: tExt } = useExtTranslations();
  const { addToast } = useToast();

  const canKick = useServerCan('impostor.kick');
  const canBan = useServerCan('impostor.ban');

  const [target, setTarget] = useState<ImpostorClient | null>(null);
  const [openModal, setOpenModal] = useState<'kick' | 'ban' | null>(null);
  const [reason, setReason] = useState('');

  const open = (client: ImpostorClient, modal: 'kick' | 'ban') => {
    setTarget(client);
    setReason('');
    setOpenModal(modal);
  };

  const closeModal = () => setOpenModal(null);

  const doKick = async () => {
    if (!target) return;

    await kickPlayer(serverUuid, target.clientId, { reason: reason || undefined })
      .then(() => {
        addToast(tExt('players.toast.kicked', {}), 'success');
        onChanged();
      })
      .catch((err) => addToast(httpErrorToHuman(err), 'error'));
  };

  const doBan = async () => {
    if (!target) return;

    await banPlayer(serverUuid, target.clientId, { reason: reason || undefined })
      .then(() => {
        addToast(tExt('players.toast.banned', {}), 'success');
        onChanged();
      })
      .catch((err) => addToast(httpErrorToHuman(err), 'error'));
  };

  return (
    <>
      <ConfirmationModal
        opened={openModal === 'kick'}
        onClose={closeModal}
        title={tExt('players.modal.kick.title', { name: target?.name ?? '' })}
        confirm={tExt('players.kick', {})}
        onConfirmed={doKick}
      >
        <TextInput
          label={tExt('players.modal.kick.label', {})}
          placeholder={tExt('players.modal.kick.placeholder', {})}
          value={reason}
          onChange={(e) => setReason(e.target.value)}
        />
      </ConfirmationModal>

      <ConfirmationModal
        opened={openModal === 'ban'}
        onClose={closeModal}
        title={tExt('players.modal.ban.title', { name: target?.name ?? '' })}
        confirm={tExt('players.ban', {})}
        onConfirmed={doBan}
      >
        <p className='mb-2'>{tExt('players.modal.ban.body', {})}</p>
        <TextInput
          label={tExt('players.modal.ban.label', {})}
          placeholder={tExt('players.modal.ban.placeholder', {})}
          value={reason}
          onChange={(e) => setReason(e.target.value)}
        />
      </ConfirmationModal>

      <Table
        columns={[
          tExt('players.columns.name', {}),
          tExt('players.columns.clientId', {}),
          tExt('players.columns.lobby', {}),
          tExt('players.columns.ip', {}),
          tExt('players.columns.ping', {}),
          tExt('players.columns.platform', {}),
          tExt('players.columns.version', {}),
          '',
        ]}
      >
        {clients.length === 0 ? (
          <TableRow>
            <TableData colSpan={8}>
              <NoItems />
            </TableData>
          </TableRow>
        ) : (
          clients.map((client) => (
            <ContextMenu
              key={client.clientId}
              items={[
                {
                  type: 'action',
                  icon: faUserSlash,
                  label: tExt('players.kick', {}),
                  onClick: () => open(client, 'kick'),
                  color: 'gray',
                  canAccess: canKick,
                },
                {
                  type: 'action',
                  icon: faBan,
                  label: tExt('players.ban', {}),
                  onClick: () => open(client, 'ban'),
                  color: 'red',
                  canAccess: canBan,
                },
              ]}
            >
              {({ openMenu }) => (
                <TableRow
                  onContextMenu={(e) => {
                    e.preventDefault();
                    openMenu(e.clientX, e.clientY);
                  }}
                >
                  <TableData>{client.name}</TableData>
                  <TableData>{client.clientId}</TableData>
                  <TableData>
                    {client.gameCode ? (
                      <span className='font-mono'>{client.gameCode}</span>
                    ) : (
                      <span className='text-(--mantine-color-dimmed)'>{tExt('players.noLobby', {})}</span>
                    )}
                  </TableData>
                  <TableData>
                    <span className='font-mono'>{client.ip ?? '-'}</span>
                  </TableData>
                  <TableData>{client.ping === null ? '-' : `${client.ping} ms`}</TableData>
                  <TableData>{client.platform}</TableData>
                  <TableData>{client.gameVersion}</TableData>
                  <TableData />
                </TableRow>
              )}
            </ContextMenu>
          ))
        )}
      </Table>
    </>
  );
}

import { faComment, faDoorClosed, faEye, faEyeSlash } from '@fortawesome/free-solid-svg-icons';
import { useState } from 'react';
import { httpErrorToHuman } from '@/api/axios.ts';
import Badge from '@/elements/Badge.tsx';
import ContextMenu from '@/elements/ContextMenu.tsx';
import TextInput from '@/elements/input/TextInput.tsx';
import ConfirmationModal from '@/elements/modals/ConfirmationModal.tsx';
import Table, { NoItems, TableData, TableRow } from '@/elements/Table.tsx';
import { useServerCan } from '@/plugins/usePermissions.ts';
import { useToast } from '@/providers/ToastProvider.tsx';
import closeGame from '../api/closeGame.ts';
import sendGameMessage from '../api/sendGameMessage.ts';
import setGamePrivacy from '../api/setGamePrivacy.ts';
import type { ImpostorGame } from '../lib/schemas.ts';
import { useExtTranslations } from '../translations.ts';

interface Props {
  serverUuid: string;
  games: ImpostorGame[];
  onChanged: () => void;
}

export default function LobbiesTable({ serverUuid, games, onChanged }: Props) {
  const { t: tExt } = useExtTranslations();
  const { addToast } = useToast();

  const canManage = useServerCan('impostor.manage-games');
  const canBroadcast = useServerCan('impostor.broadcast');

  const [target, setTarget] = useState<ImpostorGame | null>(null);
  const [openModal, setOpenModal] = useState<'close' | 'message' | null>(null);
  const [message, setMessage] = useState('');

  const open = (game: ImpostorGame, modal: 'close' | 'message') => {
    setTarget(game);
    setMessage('');
    setOpenModal(modal);
  };

  const closeModal = () => setOpenModal(null);

  const doClose = async () => {
    if (!target) return;

    await closeGame(serverUuid, target.code)
      .then(() => {
        addToast(tExt('lobbies.toast.closed', {}), 'success');
        onChanged();
      })
      .catch((err) => addToast(httpErrorToHuman(err), 'error'));
  };

  const doMessage = async () => {
    if (!target) return;

    await sendGameMessage(serverUuid, target.code, { message })
      .then(() => addToast(tExt('lobbies.toast.messaged', {}), 'success'))
      .catch((err) => addToast(httpErrorToHuman(err), 'error'));
  };

  const doTogglePrivacy = (game: ImpostorGame) => {
    setGamePrivacy(serverUuid, game.code, !game.isPublic)
      .then(() => {
        addToast(tExt('lobbies.toast.privacyChanged', {}), 'success');
        onChanged();
      })
      .catch((err) => addToast(httpErrorToHuman(err), 'error'));
  };

  return (
    <>
      <ConfirmationModal
        opened={openModal === 'close'}
        onClose={closeModal}
        title={tExt('lobbies.modal.close.title', { code: target?.code ?? '' })}
        confirm={tExt('lobbies.close', {})}
        onConfirmed={doClose}
      >
        {tExt('lobbies.modal.close.body', {})}
      </ConfirmationModal>

      <ConfirmationModal
        opened={openModal === 'message'}
        onClose={closeModal}
        title={tExt('lobbies.modal.message.title', { code: target?.code ?? '' })}
        confirm={tExt('lobbies.message', {})}
        confirmColor='blue'
        onConfirmed={doMessage}
      >
        <TextInput
          label={tExt('lobbies.modal.message.label', {})}
          placeholder={tExt('lobbies.modal.message.placeholder', {})}
          value={message}
          onChange={(e) => setMessage(e.target.value)}
        />
      </ConfirmationModal>

      <Table
        columns={[
          tExt('lobbies.columns.code', {}),
          tExt('lobbies.columns.state', {}),
          tExt('lobbies.columns.players', {}),
          tExt('lobbies.columns.map', {}),
          tExt('lobbies.columns.privacy', {}),
          tExt('lobbies.columns.host', {}),
          '',
        ]}
      >
        {games.length === 0 ? (
          <TableRow>
            <TableData colSpan={7}>
              <NoItems />
            </TableData>
          </TableRow>
        ) : (
          games.map((game) => (
            <ContextMenu
              key={game.code}
              items={[
                {
                  type: 'action',
                  icon: faComment,
                  label: tExt('lobbies.message', {}),
                  onClick: () => open(game, 'message'),
                  color: 'gray',
                  canAccess: canBroadcast,
                },
                {
                  type: 'action',
                  icon: game.isPublic ? faEyeSlash : faEye,
                  label: game.isPublic ? tExt('lobbies.makePrivate', {}) : tExt('lobbies.makePublic', {}),
                  onClick: () => doTogglePrivacy(game),
                  color: 'gray',
                  canAccess: canManage,
                },
                {
                  type: 'action',
                  icon: faDoorClosed,
                  label: tExt('lobbies.close', {}),
                  onClick: () => open(game, 'close'),
                  color: 'red',
                  canAccess: canManage,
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
                  <TableData>
                    <span className='font-mono font-semibold'>{game.code}</span>
                  </TableData>
                  <TableData>
                    <Badge color={game.state === 'Started' ? 'green' : 'gray'}>{game.state}</Badge>
                  </TableData>
                  <TableData>
                    {game.playerCount} / {game.maxPlayers}
                  </TableData>
                  <TableData>{game.map}</TableData>
                  <TableData>
                    <Badge color={game.isPublic ? 'blue' : 'gray'}>
                      {game.isPublic ? tExt('lobbies.public', {}) : tExt('lobbies.private', {})}
                    </Badge>
                  </TableData>
                  <TableData>{game.hostName ?? '-'}</TableData>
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

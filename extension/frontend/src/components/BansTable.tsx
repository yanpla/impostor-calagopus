import { faTrash } from '@fortawesome/free-solid-svg-icons';
import { Stack } from '@mantine/core';
import { useState } from 'react';
import { httpErrorToHuman } from '@/api/axios.ts';
import ContextMenu from '@/elements/ContextMenu.tsx';
import TextInput from '@/elements/input/TextInput.tsx';
import ConfirmationModal from '@/elements/modals/ConfirmationModal.tsx';
import Table, { NoItems, TableData, TableRow } from '@/elements/Table.tsx';
import { useServerCan } from '@/plugins/usePermissions.ts';
import { useToast } from '@/providers/ToastProvider.tsx';
import banIp from '../api/banIp.ts';
import unbanIp from '../api/unbanIp.ts';
import type { ImpostorBan } from '../lib/schemas.ts';
import { useExtTranslations } from '../translations.ts';

interface Props {
  serverUuid: string;
  bans: ImpostorBan[];
  addOpened: boolean;
  onAddClose: () => void;
  onChanged: () => void;
}

export default function BansTable({ serverUuid, bans, addOpened, onAddClose, onChanged }: Props) {
  const { t: tExt } = useExtTranslations();
  const { addToast } = useToast();

  const canBan = useServerCan('impostor.ban');

  const [target, setTarget] = useState<ImpostorBan | null>(null);
  const [newIp, setNewIp] = useState('');
  const [newReason, setNewReason] = useState('');

  const doAdd = async () => {
    await banIp(serverUuid, { ip: newIp, reason: newReason || undefined })
      .then(() => {
        addToast(tExt('bans.toast.added', {}), 'success');
        setNewIp('');
        setNewReason('');
        onAddClose();
        onChanged();
      })
      .catch((err) => addToast(httpErrorToHuman(err), 'error'));
  };

  const doRemove = async () => {
    if (!target) return;

    await unbanIp(serverUuid, target.ip)
      .then(() => {
        addToast(tExt('bans.toast.removed', {}), 'success');
        onChanged();
      })
      .catch((err) => addToast(httpErrorToHuman(err), 'error'));
  };

  return (
    <>
      <ConfirmationModal
        opened={addOpened}
        onClose={onAddClose}
        title={tExt('bans.modal.add.title', {})}
        confirm={tExt('bans.add', {})}
        onConfirmed={doAdd}
      >
        <Stack>
          <TextInput
            label={tExt('bans.modal.add.ipLabel', {})}
            placeholder={tExt('bans.modal.add.ipPlaceholder', {})}
            value={newIp}
            onChange={(e) => setNewIp(e.target.value)}
          />
          <TextInput
            label={tExt('bans.modal.add.reasonLabel', {})}
            placeholder={tExt('bans.modal.add.reasonPlaceholder', {})}
            value={newReason}
            onChange={(e) => setNewReason(e.target.value)}
          />
        </Stack>
      </ConfirmationModal>

      <ConfirmationModal
        opened={target !== null}
        onClose={() => setTarget(null)}
        title={tExt('bans.modal.remove.title', { ip: target?.ip ?? '' })}
        confirm={tExt('bans.remove', {})}
        onConfirmed={doRemove}
      >
        {tExt('bans.modal.remove.body', {})}
      </ConfirmationModal>

      <Table
        columns={[tExt('bans.columns.ip', {}), tExt('bans.columns.reason', {}), tExt('bans.columns.created', {}), '']}
      >
        {bans.length === 0 ? (
          <TableRow>
            <TableData colSpan={4}>
              <NoItems />
            </TableData>
          </TableRow>
        ) : (
          bans.map((ban) => (
            <ContextMenu
              key={ban.ip}
              items={[
                {
                  type: 'action',
                  icon: faTrash,
                  label: tExt('bans.remove', {}),
                  onClick: () => setTarget(ban),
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
                  <TableData>
                    <span className='font-mono'>{ban.ip}</span>
                  </TableData>
                  <TableData>
                    {ban.reason ?? <span className='text-(--mantine-color-dimmed)'>{tExt('bans.noReason', {})}</span>}
                  </TableData>
                  <TableData>{new Date(ban.createdAt).toLocaleString()}</TableData>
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

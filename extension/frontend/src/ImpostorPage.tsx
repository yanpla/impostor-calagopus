import { faBan, faBullhorn, faClock, faDoorOpen, faPlay, faPlus, faUsers } from '@fortawesome/free-solid-svg-icons';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { Group, SimpleGrid } from '@mantine/core';
import { useState } from 'react';
import { httpErrorToHuman } from '@/api/axios.ts';
import Alert from '@/elements/Alert.tsx';
import Button from '@/elements/Button.tsx';
import { ServerCan } from '@/elements/Can.tsx';
import ServerContentContainer from '@/elements/containers/ServerContentContainer.tsx';
import TextInput from '@/elements/input/TextInput.tsx';
import ConfirmationModal from '@/elements/modals/ConfirmationModal.tsx';
import StatCard from '@/elements/StatCard.tsx';
import Tabs from '@/elements/Tabs.tsx';
import { usePollingResource } from '@/plugins/usePollingResource.ts';
import { useToast } from '@/providers/ToastProvider.tsx';
import { useServerStore } from '@/stores/server.ts';
import broadcast from './api/broadcast.ts';
import getState from './api/getState.ts';
import BansTable from './components/BansTable.tsx';
import LobbiesTable from './components/LobbiesTable.tsx';
import PlayersTable from './components/PlayersTable.tsx';
import { impostorKeys } from './lib/queryKeys.ts';
import { useExtTranslations } from './translations.ts';

function formatUptime(seconds: number): string {
  const days = Math.floor(seconds / 86400);
  const hours = Math.floor((seconds % 86400) / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);

  if (days > 0) return `${days}d ${hours}h`;
  if (hours > 0) return `${hours}h ${minutes}m`;
  return `${minutes}m`;
}

export default function ImpostorPage() {
  const { t: tExt } = useExtTranslations();
  const { addToast } = useToast();
  const server = useServerStore((state) => state.server);

  const [tab, setTab] = useState<string | null>('lobbies');
  const [broadcastOpen, setBroadcastOpen] = useState(false);
  const [addBanOpen, setAddBanOpen] = useState(false);
  const [message, setMessage] = useState('');

  const { data, error, refetch } = usePollingResource({
    queryKey: impostorKeys.state(server.uuid),
    queryFn: () => getState(server.uuid),
    interval: 5000,
    // The page renders its own explanation of what went wrong, so don't also toast on every poll.
    silent: true,
    retryOnError: 2,
  });

  const doBroadcast = async () => {
    await broadcast(server.uuid, { message })
      .then(() => {
        addToast(tExt('broadcast.toast.sent', {}), 'success');
        setMessage('');
      })
      .catch((err) => addToast(httpErrorToHuman(err), 'error'));
  };

  // The backend answers 404 with a message naming the handshake file when the plugin has never
  // run. Anything else is almost always the server being stopped.
  const errorMessage = error ? httpErrorToHuman(error) : null;
  const notInstalled = !!errorMessage && /admin\.json/i.test(errorMessage);

  return (
    <ServerContentContainer
      title={tExt('title', {})}
      contentRight={
        <ServerCan action='impostor.broadcast'>
          <Button
            color='blue'
            leftSection={<FontAwesomeIcon icon={faBullhorn} />}
            onClick={() => setBroadcastOpen(true)}
            disabled={!data}
          >
            {tExt('broadcast.button', {})}
          </Button>
        </ServerCan>
      }
    >
      <ConfirmationModal
        opened={broadcastOpen}
        onClose={() => setBroadcastOpen(false)}
        title={tExt('broadcast.modal.title', {})}
        confirm={tExt('broadcast.button', {})}
        confirmColor='blue'
        onConfirmed={doBroadcast}
      >
        <TextInput
          label={tExt('broadcast.modal.label', {})}
          placeholder={tExt('broadcast.modal.placeholder', {})}
          value={message}
          onChange={(e) => setMessage(e.target.value)}
        />
      </ConfirmationModal>

      {!data && errorMessage ? (
        <Alert
          color={notInstalled ? 'yellow' : 'red'}
          title={notInstalled ? tExt('notInstalled.title', {}) : tExt('offline.title', {})}
        >
          {notInstalled ? tExt('notInstalled.body', {}).md() : tExt('offline.body', {})}
        </Alert>
      ) : null}

      {data ? (
        <>
          <SimpleGrid cols={{ base: 1, sm: 2, lg: 5 }} mb='md'>
            <StatCard icon={faDoorOpen} label={tExt('stat.lobbies', {})} value={String(data.totals.games)} />
            <StatCard icon={faUsers} label={tExt('stat.players', {})} value={String(data.totals.players)} />
            <StatCard icon={faPlay} label={tExt('stat.inProgress', {})} value={String(data.totals.activeGames)} />
            <StatCard icon={faBan} label={tExt('stat.bannedIps', {})} value={String(data.totals.bannedIps)} />
            <StatCard icon={faClock} label={tExt('stat.uptime', {})} value={formatUptime(data.server.uptimeSeconds)} />
          </SimpleGrid>

          <Tabs value={tab} onChange={setTab}>
            <Group justify='space-between' mb='md'>
              <Tabs.List>
                <Tabs.Tab value='lobbies'>{tExt('tab.lobbies', {})}</Tabs.Tab>
                <Tabs.Tab value='players'>{tExt('tab.players', {})}</Tabs.Tab>
                <Tabs.Tab value='bans'>{tExt('tab.bans', {})}</Tabs.Tab>
              </Tabs.List>

              {tab === 'bans' ? (
                <ServerCan action='impostor.ban'>
                  <Button
                    color='red'
                    leftSection={<FontAwesomeIcon icon={faPlus} />}
                    onClick={() => setAddBanOpen(true)}
                  >
                    {tExt('bans.add', {})}
                  </Button>
                </ServerCan>
              ) : null}
            </Group>

            <Tabs.Panel value='lobbies'>
              <LobbiesTable serverUuid={server.uuid} games={data.games} onChanged={refetch} />
            </Tabs.Panel>

            <Tabs.Panel value='players'>
              <PlayersTable serverUuid={server.uuid} clients={data.clients} onChanged={refetch} />
            </Tabs.Panel>

            <Tabs.Panel value='bans'>
              <BansTable
                serverUuid={server.uuid}
                bans={data.bans}
                addOpened={addBanOpen}
                onAddClose={() => setAddBanOpen(false)}
                onChanged={refetch}
              />
            </Tabs.Panel>
          </Tabs>
        </>
      ) : null}
    </ServerContentContainer>
  );
}

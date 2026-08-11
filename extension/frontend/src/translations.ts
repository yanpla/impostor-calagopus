import { defineEnglishItem, defineTranslations } from 'shared';

const translations = defineTranslations({
  items: {
    lobby: defineEnglishItem('Lobby', 'Lobbies'),
    player: defineEnglishItem('Player', 'Players'),
  },
  translations: {
    title: 'Impostor',

    stat: {
      lobbies: 'Lobbies',
      players: 'Players',
      inProgress: 'In Progress',
      bannedIps: 'Banned IPs',
      uptime: 'Uptime',
    },

    tab: {
      lobbies: 'Lobbies',
      players: 'Players',
      bans: 'Bans',
    },

    notInstalled: {
      title: 'Admin plugin not detected',
      body: "This server has no `calagopus/admin.json`. Drop `Impostor.Plugins.CalagopusAdmin.dll` into the server's `plugins` folder and start the server once, then reload this page.",
    },

    offline: {
      title: 'Server unreachable',
      body: 'The Impostor admin API did not answer. The server is most likely stopped.',
    },

    lobbies: {
      empty: 'No lobbies are open right now.',
      columns: {
        code: 'Code',
        state: 'State',
        players: 'Players',
        map: 'Map',
        privacy: 'Privacy',
        host: 'Host',
      },
      public: 'Public',
      private: 'Private',
      makePublic: 'Make public',
      makePrivate: 'Make private',
      message: 'Send message',
      close: 'Close lobby',
      modal: {
        close: {
          title: 'Close lobby {code}?',
          body: 'Every player in this lobby will be disconnected. This cannot be undone.',
        },
        message: {
          title: 'Message lobby {code}',
          label: 'Message',
          placeholder: 'Shown in the lobby chat',
        },
      },
      toast: {
        closed: 'Lobby closed.',
        messaged: 'Message sent.',
        privacyChanged: 'Lobby privacy updated.',
      },
    },

    players: {
      empty: 'Nobody is connected right now.',
      columns: {
        name: 'Name',
        clientId: 'Client',
        lobby: 'Lobby',
        ip: 'IP Address',
        ping: 'Ping',
        platform: 'Platform',
        version: 'Version',
      },
      noLobby: 'Not in a lobby',
      kick: 'Kick',
      ban: 'Ban',
      modal: {
        kick: {
          title: 'Kick {name}?',
          label: 'Reason',
          placeholder: 'Shown to the player (optional)',
        },
        ban: {
          title: 'Ban {name}?',
          body: 'This bans the address they are connected from, and disconnects them.',
          label: 'Reason',
          placeholder: 'Recorded on the ban list (optional)',
        },
      },
      toast: {
        kicked: 'Player kicked.',
        banned: 'Player banned.',
      },
    },

    bans: {
      empty: 'No addresses are banned.',
      columns: {
        ip: 'IP Address',
        reason: 'Reason',
        created: 'Banned',
      },
      noReason: 'No reason given',
      add: 'Ban an IP',
      remove: 'Remove ban',
      modal: {
        add: {
          title: 'Ban an IP address',
          ipLabel: 'IP address',
          ipPlaceholder: '203.0.113.7',
          reasonLabel: 'Reason',
          reasonPlaceholder: 'Optional',
        },
        remove: {
          title: 'Unban {ip}?',
          body: 'This address will be able to connect again.',
        },
      },
      toast: {
        added: 'IP banned.',
        removed: 'Ban removed.',
      },
    },

    broadcast: {
      button: 'Broadcast',
      modal: {
        title: 'Broadcast to every lobby',
        label: 'Message',
        placeholder: 'Shown in the chat of every open lobby',
      },
      toast: {
        sent: 'Broadcast sent.',
      },
    },
  },
});

export const useExtTranslations = translations.useTranslations.bind(translations);
export const getExtTranslations = translations.getTranslations.bind(translations);

export default translations;

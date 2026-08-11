import { z } from 'zod';

export const gamePlayerSchema = z.object({
  clientId: z.number(),
  name: z.string(),
  isHost: z.boolean(),
  isImpostor: z.boolean(),
  isDead: z.boolean(),
  ip: z.string().nullable(),
  ping: z.number().nullable(),
});

export const gameSchema = z.object({
  code: z.string(),
  displayName: z.string().nullable(),
  state: z.string(),
  isPublic: z.boolean(),
  playerCount: z.number(),
  maxPlayers: z.number(),
  impostorCount: z.number(),
  map: z.string(),
  gameMode: z.string(),
  hostClientId: z.number().nullable(),
  hostName: z.string().nullable(),
  players: z.array(gamePlayerSchema),
});

export const clientSchema = z.object({
  clientId: z.number(),
  name: z.string(),
  ip: z.string().nullable(),
  ping: z.number().nullable(),
  gameCode: z.string().nullable(),
  platform: z.string(),
  gameVersion: z.string(),
  language: z.string(),
  isConnected: z.boolean(),
});

export const banSchema = z.object({
  ip: z.string(),
  reason: z.string().nullable(),
  createdAt: z.string(),
});

export const impostorStateSchema = z.object({
  server: z.object({
    uptimeSeconds: z.number(),
    startedAt: z.string(),
    runtime: z.string(),
    os: z.string(),
    pid: z.number(),
    pluginVersion: z.string(),
  }),
  totals: z.object({
    games: z.number(),
    players: z.number(),
    publicGames: z.number(),
    activeGames: z.number(),
    bannedIps: z.number(),
  }),
  games: z.array(gameSchema),
  clients: z.array(clientSchema),
  bans: z.array(banSchema),
});

export type ImpostorState = z.infer<typeof impostorStateSchema>;
export type ImpostorGame = z.infer<typeof gameSchema>;
export type ImpostorClient = z.infer<typeof clientSchema>;
export type ImpostorBan = z.infer<typeof banSchema>;

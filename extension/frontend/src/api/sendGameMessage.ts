import { z } from 'zod';
import { axiosInstance } from '@/api/axios.ts';
import { serializeForApi } from '@/lib/api-transform.ts';

export const gameMessageSchema = z.object({
  message: z.string().min(1).max(512),
});

export default async (serverUuid: string, code: string, data: z.infer<typeof gameMessageSchema>): Promise<void> => {
  await axiosInstance.post(
    `/api/client/servers/${serverUuid}/impostor/games/${encodeURIComponent(code)}/message`,
    serializeForApi(gameMessageSchema, data),
  );
};

import { z } from 'zod';
import { axiosInstance } from '@/api/axios.ts';
import { serializeForApi } from '@/lib/api-transform.ts';

export const closeGameSchema = z.object({
  reason: z.string().max(255).optional(),
});

export default async (serverUuid: string, code: string, data: z.infer<typeof closeGameSchema> = {}): Promise<void> => {
  await axiosInstance.post(
    `/api/client/servers/${serverUuid}/impostor/games/${encodeURIComponent(code)}/close`,
    serializeForApi(closeGameSchema, data),
  );
};

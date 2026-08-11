import { z } from 'zod';
import { axiosInstance } from '@/api/axios.ts';
import { serializeForApi } from '@/lib/api-transform.ts';

export const kickPlayerSchema = z.object({
  reason: z.string().max(255).optional(),
});

export default async (
  serverUuid: string,
  clientId: number,
  data: z.infer<typeof kickPlayerSchema> = {},
): Promise<void> => {
  await axiosInstance.post(
    `/api/client/servers/${serverUuid}/impostor/players/${clientId}/kick`,
    serializeForApi(kickPlayerSchema, data),
  );
};

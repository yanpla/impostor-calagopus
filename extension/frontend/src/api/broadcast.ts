import { z } from 'zod';
import { axiosInstance } from '@/api/axios.ts';
import { serializeForApi } from '@/lib/api-transform.ts';

export const broadcastSchema = z.object({
  message: z.string().min(1).max(512),
});

export default async (serverUuid: string, data: z.infer<typeof broadcastSchema>): Promise<void> => {
  await axiosInstance.post(
    `/api/client/servers/${serverUuid}/impostor/broadcast`,
    serializeForApi(broadcastSchema, data),
  );
};

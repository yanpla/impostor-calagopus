import { z } from 'zod';
import { axiosInstance } from '@/api/axios.ts';
import { serializeForApi } from '@/lib/api-transform.ts';

export const banIpSchema = z.object({
  ip: z.string().min(1),
  reason: z.string().max(255).optional(),
});

export default async (serverUuid: string, data: z.infer<typeof banIpSchema>): Promise<void> => {
  await axiosInstance.post(`/api/client/servers/${serverUuid}/impostor/bans`, serializeForApi(banIpSchema, data));
};

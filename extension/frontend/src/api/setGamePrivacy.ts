import { z } from 'zod';
import { axiosInstance } from '@/api/axios.ts';
import { serializeForApi } from '@/lib/api-transform.ts';

export const gamePrivacySchema = z.object({
  isPublic: z.boolean(),
});

export default async (serverUuid: string, code: string, isPublic: boolean): Promise<void> => {
  await axiosInstance.put(
    `/api/client/servers/${serverUuid}/impostor/games/${encodeURIComponent(code)}/privacy`,
    serializeForApi(gamePrivacySchema, { isPublic }),
  );
};

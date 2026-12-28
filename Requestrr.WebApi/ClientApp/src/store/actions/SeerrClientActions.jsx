export const SEERR_SET_CLIENT = "downloadClients:set_seerr_client";

export function setSeerrClient(settings) {
    return {
        type: SEERR_SET_CLIENT,
        payload: settings
    };
};
import { setSeerrClient } from "./SeerrClientActions"
export const SEERR_SET_SONARR_SERVICE_SETTINGS = "tvShowClients:load_seerr_profiles";
export const SEERR_LOAD_SONARR_SERVICE_SETTINGS = "tvShowClients:set_seerr_profiles";

export function isLoadingSonarrServiceSettings(isLoading) {
    return {
        type: SEERR_LOAD_SONARR_SERVICE_SETTINGS,
        payload: isLoading
    };
};

export function setSonarrServiceSettings(sonarrServiceSettings) {
    return {
        type: SEERR_SET_SONARR_SERVICE_SETTINGS,
        payload: sonarrServiceSettings
    };
};

export function addSeerrTvShowCategory(category) {
    return (dispatch, getState) => {
        const state = getState();

        var categories = [...state.tvShows.seerr.categories];
        categories.push(category);

        var seerr = {
            ...state.tvShows.seerr,
            categories: categories,
        };

        dispatch(setSeerrClient({
            seerr: seerr
        }));

        return new Promise((resolve, reject) => {
            return { ok: false };
        });
    };
};

export function removeSeerrTvShowCategory(categoryId) {
    return (dispatch, getState) => {
        const state = getState();

        var categories = [...state.tvShows.seerr.categories];
        categories = categories.filter(x => x.id !== categoryId);

        var seerr = {
            ...state.tvShows.seerr,
            categories: categories,
        };

        dispatch(setSeerrClient({
            seerr: seerr
        }));

        return new Promise((resolve, reject) => {
            return { ok: false };
        });
    };
};

export function setSeerrTvShowCategory(categoryId, field, data) {
    return (dispatch, getState) => {
        const state = getState();

        var categories = [...state.tvShows.seerr.categories];

        for (let index = 0; index < categories.length; index++) {
            if (categories[index].id === categoryId) {
                var category = { ...categories[index] };

                if (field === "name") {
                    category.name = data;
                }
                else if (field === "serviceId") {
                    category.serviceId = data;
                }
                else if (field === "profileId") {
                    category.profileId = data;
                }
                else if (field === "languageProfileId") {
                    category.languageProfileId = data;
                }
                else if (field === "rootFolder") {
                    category.rootFolder = data;
                }
                else if (field === "tags") {
                    const serviceId = category.serviceId;
                    category.tags = (state.tvShows.seerr.sonarrServiceSettings.sonarrServices.some(x => x.id === serviceId) ? state.tvShows.seerr.sonarrServiceSettings.sonarrServices.filter(x => x.id === serviceId)[0].tags : []).filter(x => data.includes(x.id)).map(x => x.id);
                }
                else if (field === "is4K") {
                    category.is4K = data;
                }

                categories[index] = category;
            }
        }

        var seerr = {
            ...state.tvShows.seerr,
            categories: categories,
        };

        dispatch(setSeerrClient({
            seerr: seerr
        }));

        return new Promise((resolve, reject) => {
            return { ok: false };
        });
    };
};

export function setSonarrCategories(categories) {
    return (dispatch, getState) => {

        const state = getState();
        var seerr = {
            ...state.tvShows.seerr,
            categories: [...categories],
        };

        dispatch(setSeerrClient({
            seerr: seerr
        }));

        return new Promise((resolve, reject) => {
            return { ok: false };
        });
    };
};

export function setSeerrTvShowConnectionSettings(connectionSettings) {
    return (dispatch, getState) => {
        const state = getState();

        var seerr = {
            ...state.tvShows.seerr,
            hostname: connectionSettings.hostname,
            port: connectionSettings.port,
            apiKey: connectionSettings.apiKey,
            useSSL: connectionSettings.useSSL,
            useMovieIssue: connectionSettings.useMovieIssue,
            useTVIssue: connectionSettings.useTVIssue,
            tagRequestsWithDiscordUsername: connectionSettings.tagRequestsWithDiscordUsername,
            version: connectionSettings.version,
        };

        dispatch(setSeerrClient({
            seerr: seerr
        }));

        return new Promise((resolve, reject) => {
            return { ok: false };
        });
    };
};

export function loadSonarrServiceSettings(forceReload) {
    return (dispatch, getState) => {
        const state = getState();

        var seerr = state.tvShows.seerr;

        if ((!seerr.hasLoadedSonarrServiceSettings && !seerr.isLoadinSonarrServiceSettings) || forceReload) {
            dispatch(isLoadingSonarrServiceSettings(true));

            return fetch("../api/tvShows/seerr/sonarr", {
                method: 'POST',
                headers: {
                    'Accept': 'application/json',
                    'Content-Type': 'application/json',
                    'Authorization': `Bearer ${state.user.token}`
                },
                body: JSON.stringify({
                    "Hostname": seerr.hostname,
                    "Port": Number(seerr.port),
                    "ApiKey": seerr.apiKey,
                    "UseSSL": seerr.useSSL,
                    "UseMovieIssue": seerr.UseMovieIssue,
                    "UseTVIssue": seerr.UseTVIssue,
                    "Version": seerr.version,
                })
            })
                .then(data => {
                    if (data.status !== 200) {
                        throw new Error("Bad request.");
                    }

                    return data;
                })
                .then(data => data.json())
                .then(data => {
                    dispatch(setSonarrServiceSettings({ ok: true, data: data }));

                    return {
                        ok: true,
                        paths: data
                    }
                })
                .catch(err => {
                    dispatch(setSonarrServiceSettings({ ok: false, data: { sonarrServices: [] } }));
                    return { ok: false };
                })
        }
        else {
            return new Promise((resolve, reject) => {
                return { ok: false };
            });
        }
    };
};

export function testSeerrTvShowSettings(settings) {
    return (dispatch, getState) => {
        const state = getState();

        return fetch("../api/tvShows/seerr/test", {
            method: 'POST',
            headers: {
                'Accept': 'application/json',
                'Content-Type': 'application/json',
                'Authorization': `Bearer ${state.user.token}`
            },
            body: JSON.stringify({
                "Hostname": settings.hostname,
                "Port": Number(settings.port),
                "ApiKey": settings.apiKey,
                'DefaultApiUserID': settings.defaultApiUserID,
                "UseSSL": settings.useSSL,
                "Version": settings.version,
            })
        })
            .then(data => data.json())
            .then(data => {
                dispatch(loadSonarrServiceSettings(true));

                if (data.ok) {
                    return { ok: true };
                }

                return { ok: false, error: data };
            });
    };
};

export function saveSeerrTvShowClient(saveModel) {
    return (dispatch, getState) => {
        const state = getState();

        var tvShows = {
            DefaultApiUserID: saveModel.seerr.defaultApiUserID,
            TagRequestsWithDiscordUsername: saveModel.seerr.tagRequestsWithDiscordUsername,
            Categories: state.tvShows.seerr.categories
        }

        return fetch("../api/tvShows/seerr", {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'Accept': 'application/json',
                'Authorization': `Bearer ${state.user.token}`
            },
            body: JSON.stringify({
                'Hostname': saveModel.seerr.hostname,
                'Port': Number(saveModel.seerr.port),
                'ApiKey': saveModel.seerr.apiKey,
                'Restrictions': saveModel.restrictions,
                'TvShows': tvShows,
                'UseSSL': saveModel.seerr.useSSL,
                "UseMovieIssue": saveModel.seerr.useMovieIssue,
                "UseTVIssue": saveModel.seerr.useTVIssue,
                'Version': saveModel.seerr.version,
            })
        })
            .then(data => data.json())
            .then(data => {
                if (data.ok) {
                    return { ok: true };
                }

                return { ok: false, error: data };
            });
    }
};

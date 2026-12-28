import { setSeerrClient } from "./SeerrClientActions"
export const SEERR_SET_RADARR_SERVICE_SETTINGS = "movieClients:load_seerr_profiles";
export const SEERR_LOAD_RADARR_SERVICE_SETTINGS = "movieClients:set_seerr_profiles";

export function isLoadingRadarrServiceSettings(isLoading) {
    return {
        type: SEERR_LOAD_RADARR_SERVICE_SETTINGS,
        payload: isLoading
    };
};

export function setRadarrServiceSettings(radarrServiceSettings) {
    return {
        type: SEERR_SET_RADARR_SERVICE_SETTINGS,
        payload: radarrServiceSettings
    };
};

export function addSeerrMovieCategory(category) {
    return (dispatch, getState) => {
        const state = getState();

        var categories = [...state.movies.seerr.categories];
        categories.push(category);

        var seerr = {
            ...state.movies.seerr,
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

export function removeSeerrMovieCategory(categoryId) {
    return (dispatch, getState) => {
        const state = getState();

        var categories = [...state.movies.seerr.categories];
        categories = categories.filter(x => x.id !== categoryId);

        var seerr = {
            ...state.movies.seerr,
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

export function setSeerrMovieCategory(categoryId, field, data) {
    return (dispatch, getState) => {
        const state = getState();

        var categories = [...state.movies.seerr.categories];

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
                else if (field === "rootFolder") {
                    category.rootFolder = data;
                }
                else if (field === "tags") {
                    const serviceId = category.serviceId;
                    category.tags = (state.movies.seerr.radarrServiceSettings.radarrServices.some(x => x.id === serviceId) ? state.movies.seerr.radarrServiceSettings.radarrServices.filter(x => x.id === serviceId)[0].tags : []).filter(x => data.includes(x.id)).map(x => x.id);
                }
                else if (field === "is4K") {
                    category.is4K = data;
                }

                categories[index] = category
            }
        }

        var seerr = {
            ...state.movies.seerr,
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

export function setRadarrCategories(categories) {
    return (dispatch, getState) => {

        const state = getState();
        var seerr = {
            ...state.movies.seerr,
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

export function setSeerrMovieConnectionSettings(connectionSettings) {
    return (dispatch, getState) => {
        const state = getState();

        var seerr = {
            ...state.movies.seerr,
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

export function loadRadarrServiceSettings(forceReload) {
    return (dispatch, getState) => {
        const state = getState();

        var seerr = state.movies.seerr;

        if ((!seerr.hasLoadedRadarrServiceSettings && !seerr.isLoadinRadarrServiceSettings) || forceReload) {
            dispatch(isLoadingRadarrServiceSettings(true));

            return fetch("../api/movies/seerr/radarr", {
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
                    "UseMovieIssue": seerr.useMovieIssue,
                    "UseTVIssue": seerr.useTVIssue,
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
                    dispatch(setRadarrServiceSettings({ ok: true, data: data }));

                    return {
                        ok: true,
                        paths: data
                    };
                })
                .catch(err => {
                    dispatch(setRadarrServiceSettings({ ok: false, data: { radarrServices: [] } }));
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

export function testSeerrMovieSettings(settings) {
    return (dispatch, getState) => {
        const state = getState();

        return fetch("../api/movies/seerr/test", {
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
                dispatch(loadRadarrServiceSettings(true));

                if (data.ok) {
                    return { ok: true };
                }

                return { ok: false, error: data };
            });
    };
};

export function saveSeerrMovieClient(saveModel) {
    return (dispatch, getState) => {
        const state = getState();

        var movies = {
            DefaultApiUserID: saveModel.seerr.defaultApiUserID,
            TagRequestsWithDiscordUsername: saveModel.seerr.tagRequestsWithDiscordUsername,
            Categories: state.movies.seerr.categories
        }

        return fetch("../api/movies/seerr", {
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
                'Movies': movies,
                'UseSSL': saveModel.seerr.useSSL,
                'UseMovieIssue': saveModel.seerr.useMovieIssue,
                'UseTVIssue': saveModel.seerr.useTVIssue,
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
